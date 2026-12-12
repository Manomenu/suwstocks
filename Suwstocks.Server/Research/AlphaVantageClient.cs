using System.Text.Json;
using Microsoft.Extensions.Options;
using Suwstocks.Ontology.Knowledge;

namespace Suwstocks.Server.Research;

internal sealed partial class AlphaVantageClient(
    HttpClient http,
    AlphaVantagePace pace,
    IOptions<AlphaVantageOptions> options,
    ILogger<AlphaVantageClient> logger
)
{
    private static readonly string[] LimitWords = ["rate limit", "requests per day", "per second", "sparingly"];

    public Uri TranscriptAddress(string ticker, string quarter) =>
        new(
            new Uri(options.Value.BaseUrl),
            $"query?function=EARNINGS_CALL_TRANSCRIPT&symbol={Uri.EscapeDataString(ticker.ToUpperInvariant())}&quarter={Uri.EscapeDataString(quarter)}"
        );

    public async Task<ServiceReply<IReadOnlyList<StatementInput>, TranscriptFailure>> TranscriptAsync(
        string ticker,
        string quarter,
        CancellationToken cancellationToken
    )
    {
        var key = options.Value.ApiKey.Trim();
        if (key.Length == 0)
        {
            LogNoAlphaVantageKey();
            return ServiceReply<IReadOnlyList<StatementInput>, TranscriptFailure>.Of(TranscriptFailure.NotConfigured);
        }
        var address = TranscriptAddress(ticker, quarter);
        try
        {
            await pace.WaitAsync(cancellationToken);
            using var response = await http.GetAsync(
                new Uri($"{address.AbsoluteUri}&apikey={Uri.EscapeDataString(key)}"),
                cancellationToken
            );
            if (!response.IsSuccessStatusCode)
            {
                LogAlphaVantageStatus((int)response.StatusCode, ticker, quarter);
                return ServiceReply<IReadOnlyList<StatementInput>, TranscriptFailure>.Of(
                    (int)response.StatusCode switch
                    {
                        StatusCodes.Status401Unauthorized or StatusCodes.Status403Forbidden => TranscriptFailure.NotConfigured,
                        StatusCodes.Status429TooManyRequests => TranscriptFailure.RateLimited,
                        _ => TranscriptFailure.Unavailable,
                    }
                );
            }
            var body = await response.Content.ReadFromJsonAsync<AlphaVantageTranscript>(JsonSerializerOptions.Web, cancellationToken);
            var statements = (body?.Transcript ?? [])
                .Where(turn => !string.IsNullOrWhiteSpace(turn.Content))
                .Select(turn => new StatementInput(
                    string.IsNullOrWhiteSpace(turn.Speaker) ? "?" : turn.Speaker.Trim(),
                    turn.Title?.Trim() ?? "",
                    turn.Content?.Trim() ?? ""
                ))
                .ToList();
            if (statements.Count > 0)
            {
                return ServiceReply<IReadOnlyList<StatementInput>, TranscriptFailure>.Of(statements);
            }
            var message = body?.Information ?? body?.Note ?? body?.ErrorMessage;
            if (message is not null)
            {
                LogAlphaVantageMessage(ticker, quarter, message.Replace(key, "***", StringComparison.Ordinal));
            }
            return ServiceReply<IReadOnlyList<StatementInput>, TranscriptFailure>.Of(Failure(body, message));
        }
        catch (Exception error)
            when (error is HttpRequestException or JsonException or OperationCanceledException && !cancellationToken.IsCancellationRequested
            )
        {
            LogNoTranscript(error.GetType().Name, ticker, quarter);
            return ServiceReply<IReadOnlyList<StatementInput>, TranscriptFailure>.Of(TranscriptFailure.Unavailable);
        }
    }

    private static TranscriptFailure Failure(AlphaVantageTranscript? body, string? message) =>
        message switch
        {
            null => TranscriptFailure.NotFound,
            _ when LimitWords.Any(word => message.Contains(word, StringComparison.OrdinalIgnoreCase)) => TranscriptFailure.RateLimited,
            _ when message.Contains("apikey", StringComparison.OrdinalIgnoreCase)
                    || message.Contains("API key", StringComparison.OrdinalIgnoreCase) => TranscriptFailure.NotConfigured,
            _ when body?.ErrorMessage is not null => TranscriptFailure.NotFound,
            _ => TranscriptFailure.Unavailable,
        };

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Call transcripts need an Alpha Vantage key: set AlphaVantage__ApiKey in .env (a free account at alphavantage.co gives one)"
    )]
    private partial void LogNoAlphaVantageKey();

    [LoggerMessage(Level = LogLevel.Warning, Message = "Alpha Vantage answered the transcript of {Ticker} {Quarter} with HTTP {Status}")]
    private partial void LogAlphaVantageStatus(int status, string ticker, string quarter);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Alpha Vantage gave no transcript of {Ticker} {Quarter}: {Message}")]
    private partial void LogAlphaVantageMessage(string ticker, string quarter, string message);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Alpha Vantage did not answer the transcript of {Ticker} {Quarter}: {Kind}")]
    private partial void LogNoTranscript(string kind, string ticker, string quarter);
}
