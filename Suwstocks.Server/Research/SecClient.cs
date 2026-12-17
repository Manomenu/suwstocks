using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Options;
using Suwstocks.Ontology.Companies;

namespace Suwstocks.Server.Research;

internal sealed partial class SecClient(HttpClient http, IOptions<SecOptions> options, ILogger<SecClient> logger)
{
    public async Task<ServiceReply<SecCompany, SecFailure>> FindCompanyAsync(Ticker ticker, CancellationToken cancellationToken) =>
        (await ListCompaniesAsync(cancellationToken)).Match(
            rows =>
                rows.FirstOrDefault(row => ticker.IsListedAs(row.Ticker)) is { } row
                    ? ServiceReply<SecCompany, SecFailure>.Of(new SecCompany(new Cik(row.Cik), ticker, row.Title))
                    : ServiceReply<SecCompany, SecFailure>.Of(SecFailure.UnknownTicker),
            ServiceReply<SecCompany, SecFailure>.Of
        );

    public async Task<ServiceReply<IReadOnlyList<SecTickerRow>, SecFailure>> ListCompaniesAsync(CancellationToken cancellationToken) =>
        (
            await GetJsonAsync<Dictionary<string, SecTickerRow>>(
                new Uri(new Uri(options.Value.BaseUrl), "files/company_tickers.json"),
                cancellationToken
            )
        ).Match(
            found => ServiceReply<IReadOnlyList<SecTickerRow>, SecFailure>.Of([.. found.Values]),
            ServiceReply<IReadOnlyList<SecTickerRow>, SecFailure>.Of
        );

    public async Task<ServiceReply<IReadOnlyList<SecFiling>, SecFailure>> ListFilingsAsync(Cik cik, CancellationToken cancellationToken) =>
        (
            await GetJsonAsync<SecSubmissions>(
                new Uri(new Uri(options.Value.DataUrl), $"submissions/CIK{cik.Padded}.json"),
                cancellationToken
            )
        ).Match(
            found => ServiceReply<IReadOnlyList<SecFiling>, SecFailure>.Of(Filings(cik, found.Filings.Recent)),
            ServiceReply<IReadOnlyList<SecFiling>, SecFailure>.Of
        );

    public Uri DocumentAddress(SecFiling filing) => new(FolderAddress(filing), filing.PrimaryDocument);

    public bool Holds(Uri address) =>
        address.AbsoluteUri.StartsWith(new Uri(new Uri(options.Value.BaseUrl), "Archives/").AbsoluteUri, StringComparison.Ordinal);

    public async Task<ServiceReply<IReadOnlyList<FilingDocument>, SecFailure>> DocumentsAsync(
        SecFiling filing,
        CancellationToken cancellationToken
    ) =>
        (
            await GetAsync(
                new Uri(FolderAddress(filing), $"{filing.AccessionNumber}-index-headers.html"),
                (content, cancel) => content.ReadAsStringAsync(cancel),
                cancellationToken
            )
        ).Match(
            headers => ServiceReply<IReadOnlyList<FilingDocument>, SecFailure>.Of(FilingDocuments.Of(headers, FolderAddress(filing))),
            ServiceReply<IReadOnlyList<FilingDocument>, SecFailure>.Of
        );

    public Task<ServiceReply<FetchedDocument, SecFailure>> FetchAsync(Uri address, CancellationToken cancellationToken) =>
        GetAsync(
            address,
            async (content, cancel) =>
                new FetchedDocument(content.Headers.ContentType?.MediaType ?? "", await content.ReadAsByteArrayAsync(cancel)),
            cancellationToken
        );

    private Uri FolderAddress(SecFiling filing) =>
        new(
            new Uri(options.Value.BaseUrl),
            $"Archives/edgar/data/{filing.Cik.Value}/{filing.AccessionNumber.Replace("-", "", StringComparison.Ordinal)}/"
        );

    public Task<ServiceReply<string, SecFailure>> ReadDocumentAsync(SecFiling filing, CancellationToken cancellationToken) =>
        GetAsync(DocumentAddress(filing), (content, cancel) => content.ReadAsStringAsync(cancel), cancellationToken);

    public Task<ServiceReply<string, SecFailure>> ReadOwnershipAsync(SecFiling filing, CancellationToken cancellationToken) =>
        GetAsync(
            DocumentAddress(filing with { PrimaryDocument = filing.PrimaryDocument[(filing.PrimaryDocument.LastIndexOf('/') + 1)..] }),
            (content, cancel) => content.ReadAsStringAsync(cancel),
            cancellationToken
        );

    public Task<ServiceReply<SecCompanyFacts, SecFailure>> ReadFactsAsync(Cik cik, CancellationToken cancellationToken) =>
        GetJsonAsync<SecCompanyFacts>(
            new Uri(new Uri(options.Value.DataUrl), $"api/xbrl/companyfacts/CIK{cik.Padded}.json"),
            cancellationToken
        );

    public async Task<ServiceReply<IReadOnlySet<int>, SecFailure>> NyseCompaniesAsync(CancellationToken cancellationToken) =>
        (
            await GetJsonAsync<SecExchangeList>(
                new Uri(new Uri(options.Value.BaseUrl), "files/company_tickers_exchange.json"),
                cancellationToken
            )
        ).Match(
            found => ServiceReply<IReadOnlySet<int>, SecFailure>.Of(found.NyseCompanies()),
            ServiceReply<IReadOnlySet<int>, SecFailure>.Of
        );

    public async Task<SecFailure?> SaveFactsArchiveAsync(string path, CancellationToken cancellationToken)
    {
        if (options.Value.UserAgent.Trim().Length == 0)
        {
            LogNoUserAgent();
            return SecFailure.NotConfigured;
        }
        var address = new Uri(new Uri(options.Value.BaseUrl), "Archives/edgar/daily-index/xbrl/companyfacts.zip");
        using var request = new HttpRequestMessage(HttpMethod.Get, address);
        request.Headers.TryAddWithoutValidation("User-Agent", options.Value.UserAgent);
        try
        {
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                LogStatus((int)response.StatusCode, address.AbsolutePath);
                return SecFailure.Unavailable;
            }
            await using var file = File.Create(path);
            await response.Content.CopyToAsync(file, cancellationToken);
            return null;
        }
        catch (Exception error)
            when (error is HttpRequestException or IOException or OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            LogNoAnswer(error.GetType().Name, address.AbsolutePath);
            return SecFailure.Unavailable;
        }
    }

    private static List<SecFiling> Filings(Cik cik, SecRecentFilings recent) =>
        [
            .. recent.AccessionNumber.Select(
                (accession, index) =>
                    new SecFiling(
                        cik,
                        accession,
                        recent.Form[index],
                        recent.FilingDate[index],
                        DateOnly.TryParse(recent.ReportDate[index], CultureInfo.InvariantCulture, out var reported) ? reported : null,
                        recent.PrimaryDocument[index],
                        recent.PrimaryDocDescription[index]
                    )
            ),
        ];

    private async Task<ServiceReply<T, SecFailure>> GetJsonAsync<T>(Uri address, CancellationToken cancellationToken)
        where T : class =>
        (
            await GetAsync(address, (content, cancel) => content.ReadFromJsonAsync<T>(JsonSerializerOptions.Web, cancel), cancellationToken)
        ).Match(
            found => found is null ? ServiceReply<T, SecFailure>.Of(SecFailure.Unavailable) : ServiceReply<T, SecFailure>.Of(found),
            ServiceReply<T, SecFailure>.Of
        );

    private async Task<ServiceReply<T, SecFailure>> GetAsync<T>(
        Uri address,
        Func<HttpContent, CancellationToken, Task<T>> read,
        CancellationToken cancellationToken
    )
    {
        if (options.Value.UserAgent.Trim().Length == 0)
        {
            LogNoUserAgent();
            return ServiceReply<T, SecFailure>.Of(SecFailure.NotConfigured);
        }
        using var request = new HttpRequestMessage(HttpMethod.Get, address);
        request.Headers.TryAddWithoutValidation("User-Agent", options.Value.UserAgent);
        try
        {
            using var response = await http.SendAsync(request, cancellationToken);
            if (response.IsSuccessStatusCode)
            {
                return ServiceReply<T, SecFailure>.Of(await read(response.Content, cancellationToken));
            }
            LogStatus((int)response.StatusCode, address.AbsolutePath);
            return ServiceReply<T, SecFailure>.Of(
                (int)response.StatusCode switch
                {
                    StatusCodes.Status404NotFound => SecFailure.NotFound,
                    StatusCodes.Status403Forbidden or StatusCodes.Status429TooManyRequests => SecFailure.Refused,
                    _ => SecFailure.Unavailable,
                }
            );
        }
        catch (Exception error)
            when (error is HttpRequestException or JsonException or OperationCanceledException && !cancellationToken.IsCancellationRequested
            )
        {
            LogNoAnswer(error.GetType().Name, address.AbsolutePath);
            return ServiceReply<T, SecFailure>.Of(SecFailure.Unavailable);
        }
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "The SEC asks every caller to declare who it is: set Sec__UserAgent in .env to a name and a contact e-mail"
    )]
    private partial void LogNoUserAgent();

    [LoggerMessage(Level = LogLevel.Warning, Message = "The SEC answered {Path} with HTTP {Status}")]
    private partial void LogStatus(int status, string path);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The SEC did not answer {Path}: {Kind}")]
    private partial void LogNoAnswer(string kind, string path);
}
