using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;

namespace Suwstocks.Server.Research;

internal sealed partial class ParallelClient(HttpClient http, IOptions<ParallelOptions> options, ILogger<ParallelClient> logger)
    : IWebSearch
{
    public const decimal FastSearchPrice = 0.001m;
    public const int ResultsPerSearch = 5;
    public const int CharactersPerSearch = ResultsPerSearch * 1500;

    private const string KeyHeader = "x-api-key";
    private const string FastMode = "fast";
    private const string SearchSku = "sku_search";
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
        if (asOf is not null)
        {
            LogNoPointInTime();
            return ServiceReply<WebSearchFound, SearchFailure>.Of(SearchFailure.Unavailable);
        }
        if (options.Value.ApiKey.Trim().Length == 0)
        {
            LogNoKey();
            return ServiceReply<WebSearchFound, SearchFailure>.Of(SearchFailure.NotConfigured);
        }
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(new Uri(options.Value.BaseUrl), "v1/search"))
        {
            Content = JsonContent.Create(
                new ParallelSearch([query], FastMode, CharactersPerSearch, new ParallelSettings(ResultsPerSearch)),
                options: Wire
            ),
        };
        request.Headers.Add(KeyHeader, options.Value.ApiKey);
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
            var answer = await response.Content.ReadFromJsonAsync<ParallelAnswer>(Wire, cancellationToken);
            return ServiceReply<WebSearchFound, SearchFailure>.Of(
                new WebSearchFound(
                    [
                        .. (answer?.Results ?? [])
                            .Where(result => Uri.IsWellFormedUriString(result.Url, UriKind.Absolute))
                            .Select(result => new FoundPage(
                                result.Url ?? "",
                                result.Title,
                                result.PublishDate,
                                string.Join("\n\n", result.Excerpts ?? [])
                            )),
                    ],
                    FastSearchPrice * (answer?.Usage?.FirstOrDefault(usage => usage.Name == SearchSku)?.Count ?? 1)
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

    [LoggerMessage(Level = LogLevel.Warning, Message = "The web search needs a Parallel key: set Parallel__ApiKey in .env")]
    private partial void LogNoKey();

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Parallel's Search API cannot search the web as it was on a past day, so a search with a day is not sent"
    )]
    private partial void LogNoPointInTime();

    [LoggerMessage(Level = LogLevel.Warning, Message = "Parallel answered v1/search with HTTP {Status}: {Error}")]
    private partial void LogStatus(int status, string error);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Parallel did not answer v1/search: {Kind}")]
    private partial void LogNoAnswer(string kind);
}
