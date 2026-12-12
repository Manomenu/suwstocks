using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;

namespace Suwstocks.Server.Research;

internal sealed partial class PerplexityClient(HttpClient http, IOptions<PerplexityOptions> options, ILogger<PerplexityClient> logger)
    : IWebSearch
{
    public const decimal FastSearchPrice = 0.001m;
    public const int ResultsPerSearch = 5;
    public const int TokensPerPage = 400;

    private const string FastSearch = "fast";
    private const int MaxLoggedBody = 500;

    private static readonly JsonSerializerOptions Wire = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public async Task<ServiceReply<WebSearchFound, SearchFailure>> SearchAsync(
        string query,
        DateOnly? asOf,
        CancellationToken cancellationToken
    )
    {
        if (options.Value.ApiKey.Trim().Length == 0)
        {
            LogNoKey();
            return ServiceReply<WebSearchFound, SearchFailure>.Of(SearchFailure.NotConfigured);
        }
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(new Uri(options.Value.BaseUrl), "search"))
        {
            Content = JsonContent.Create(
                new PerplexitySearch(query, FastSearch, ResultsPerSearch, TokensPerPage, SnapshotAsOf(asOf)),
                options: Wire
            ),
        };
        request.Headers.Authorization = new("Bearer", options.Value.ApiKey);
        try
        {
            using var response = await http.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadAsStringAsync(cancellationToken);
                LogStatus((int)response.StatusCode, body[..Math.Min(body.Length, MaxLoggedBody)]);
                return ServiceReply<WebSearchFound, SearchFailure>.Of(
                    (int)response.StatusCode switch
                    {
                        StatusCodes.Status401Unauthorized or StatusCodes.Status403Forbidden => SearchFailure.NotConfigured,
                        StatusCodes.Status402PaymentRequired => SearchFailure.OutOfCredits,
                        _ => SearchFailure.Unavailable,
                    }
                );
            }
            var answer = await response.Content.ReadFromJsonAsync<PerplexityAnswer>(Wire, cancellationToken);
            return ServiceReply<WebSearchFound, SearchFailure>.Of(
                new WebSearchFound(
                    [
                        .. (answer?.Results ?? [])
                            .Where(result => Uri.IsWellFormedUriString(result.Url, UriKind.Absolute))
                            .Select(result => new FoundPage(result.Url ?? "", result.Title, result.Date, result.Snippet ?? "")),
                    ],
                    FastSearchPrice
                )
            );
        }
        catch (Exception error)
            when (error is HttpRequestException or JsonException or OperationCanceledException && !cancellationToken.IsCancellationRequested
            )
        {
            LogNoAnswer(error.GetType().Name);
            return ServiceReply<WebSearchFound, SearchFailure>.Of(SearchFailure.Unavailable);
        }
    }

    private static string? SnapshotAsOf(DateOnly? asOf) =>
        asOf?.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The web search needs a Perplexity key: set Perplexity__ApiKey in .env")]
    private partial void LogNoKey();

    [LoggerMessage(Level = LogLevel.Warning, Message = "Perplexity answered search with HTTP {Status}: {Error}")]
    private partial void LogStatus(int status, string error);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Perplexity did not answer search: {Kind}")]
    private partial void LogNoAnswer(string kind);
}
