using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Options;
using Suwstocks.Ontology.Companies;

namespace Suwstocks.Server.Research;

internal sealed partial class SecClient(HttpClient http, IOptions<SecOptions> options, ILogger<SecClient> logger)
{
    public async Task<ServiceReply<SecCompany, SecFailure>> FindCompanyAsync(Ticker ticker, CancellationToken cancellationToken)
    {
        var rows = await GetAsync(
            new Uri(new Uri(options.Value.BaseUrl), "files/company_tickers.json"),
            (content, cancel) => content.ReadFromJsonAsync<Dictionary<string, SecTickerRow>>(JsonSerializerOptions.Web, cancel),
            cancellationToken
        );
        return rows.Match(
            found =>
                found?.Values.FirstOrDefault(row => string.Equals(row.Ticker, ticker.Value, StringComparison.OrdinalIgnoreCase)) is { } row
                    ? ServiceReply<SecCompany, SecFailure>.Of(new SecCompany(new Cik(row.Cik), ticker, row.Title))
                    : ServiceReply<SecCompany, SecFailure>.Of(SecFailure.UnknownTicker),
            ServiceReply<SecCompany, SecFailure>.Of
        );
    }

    public async Task<ServiceReply<IReadOnlyList<SecFiling>, SecFailure>> ListFilingsAsync(Cik cik, CancellationToken cancellationToken)
    {
        var submissions = await GetAsync(
            new Uri(new Uri(options.Value.DataUrl), $"submissions/CIK{cik.Padded}.json"),
            (content, cancel) => content.ReadFromJsonAsync<SecSubmissions>(JsonSerializerOptions.Web, cancel),
            cancellationToken
        );
        return submissions.Match(
            found =>
                found is null
                    ? ServiceReply<IReadOnlyList<SecFiling>, SecFailure>.Of(SecFailure.Unavailable)
                    : ServiceReply<IReadOnlyList<SecFiling>, SecFailure>.Of(Filings(cik, found.Filings.Recent)),
            ServiceReply<IReadOnlyList<SecFiling>, SecFailure>.Of
        );
    }

    public Task<ServiceReply<string, SecFailure>> ReadDocumentAsync(SecFiling filing, CancellationToken cancellationToken) =>
        GetAsync(
            new Uri(
                new Uri(options.Value.BaseUrl),
                $"Archives/edgar/data/{filing.Cik.Value}/{filing.AccessionNumber.Replace("-", "", StringComparison.Ordinal)}/{filing.PrimaryDocument}"
            ),
            (content, cancel) => content.ReadAsStringAsync(cancel),
            cancellationToken
        );

    public async Task<ServiceReply<SecCompanyFacts, SecFailure>> ReadFactsAsync(Cik cik, CancellationToken cancellationToken)
    {
        var facts = await GetAsync(
            new Uri(new Uri(options.Value.DataUrl), $"api/xbrl/companyfacts/CIK{cik.Padded}.json"),
            (content, cancel) => content.ReadFromJsonAsync<SecCompanyFacts>(JsonSerializerOptions.Web, cancel),
            cancellationToken
        );
        return facts.Match(
            found =>
                found is null
                    ? ServiceReply<SecCompanyFacts, SecFailure>.Of(SecFailure.Unavailable)
                    : ServiceReply<SecCompanyFacts, SecFailure>.Of(found),
            ServiceReply<SecCompanyFacts, SecFailure>.Of
        );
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
