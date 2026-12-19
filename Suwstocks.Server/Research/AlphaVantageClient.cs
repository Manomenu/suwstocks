using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using Suwstocks.Ontology.Knowledge;

namespace Suwstocks.Server.Research;

internal sealed partial class AlphaVantageClient(HttpClient http, IOptions<AlphaVantageOptions> options, ILogger<AlphaVantageClient> logger)
{
    private static readonly string[] LimitWords = ["rate limit", "requests per day", "per second", "sparingly"];

    private static readonly JsonSerializerOptions Wire = new(JsonSerializerDefaults.Web)
    {
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
    };

    public Uri TranscriptAddress(string ticker, string quarter) =>
        new(
            new Uri(options.Value.BaseUrl),
            $"query?function=EARNINGS_CALL_TRANSCRIPT&symbol={Uri.EscapeDataString(ticker.ToUpperInvariant())}&quarter={Uri.EscapeDataString(quarter)}"
        );

    public Uri ConsensusAddress(string ticker) =>
        new(new Uri(options.Value.BaseUrl), $"query?function=EARNINGS_ESTIMATES&symbol={Uri.EscapeDataString(ticker.ToUpperInvariant())}");

    public async Task<ServiceReply<IReadOnlyList<StatementInput>, AlphaVantageFailure>> TranscriptAsync(
        string ticker,
        string quarter,
        CancellationToken cancellationToken
    )
    {
        var reply = await AskAsync<AlphaVantageTranscript>(TranscriptAddress(ticker, quarter), $"{ticker} {quarter}", cancellationToken);
        return reply.Match(
            body =>
            {
                IReadOnlyList<StatementInput> statements =
                [
                    .. (body.Transcript ?? [])
                        .Where(turn => !string.IsNullOrWhiteSpace(turn.Content))
                        .Select(turn => new StatementInput(
                            string.IsNullOrWhiteSpace(turn.Speaker) ? "?" : turn.Speaker.Trim(),
                            turn.Title?.Trim() ?? "",
                            turn.Content?.Trim() ?? ""
                        )),
                ];
                return statements.Count > 0
                    ? ServiceReply<IReadOnlyList<StatementInput>, AlphaVantageFailure>.Of(statements)
                    : ServiceReply<IReadOnlyList<StatementInput>, AlphaVantageFailure>.Of(
                        Empty(body.ErrorMessage, body.Information, body.Note, $"{ticker} {quarter}")
                    );
            },
            ServiceReply<IReadOnlyList<StatementInput>, AlphaVantageFailure>.Of
        );
    }

    public async Task<ServiceReply<IReadOnlyList<AlphaVantageEstimate>, AlphaVantageFailure>> ConsensusAsync(
        string ticker,
        CancellationToken cancellationToken
    )
    {
        var reply = await AskAsync<AlphaVantageEstimates>(ConsensusAddress(ticker), $"{ticker} consensus", cancellationToken);
        return reply.Match(
            body =>
                body.Estimates is [_, ..] estimates
                    ? ServiceReply<IReadOnlyList<AlphaVantageEstimate>, AlphaVantageFailure>.Of(estimates)
                    : ServiceReply<IReadOnlyList<AlphaVantageEstimate>, AlphaVantageFailure>.Of(
                        Empty(body.ErrorMessage, body.Information, body.Note, $"{ticker} consensus")
                    ),
            ServiceReply<IReadOnlyList<AlphaVantageEstimate>, AlphaVantageFailure>.Of
        );
    }

    private async Task<ServiceReply<T, AlphaVantageFailure>> AskAsync<T>(Uri address, string what, CancellationToken cancellationToken)
        where T : class
    {
        var key = options.Value.ApiKey.Trim();
        if (key.Length == 0)
        {
            LogNoAlphaVantageKey();
            return ServiceReply<T, AlphaVantageFailure>.Of(AlphaVantageFailure.NotConfigured);
        }
        try
        {
            using var response = await http.GetAsync(
                new Uri($"{address.AbsoluteUri}&apikey={Uri.EscapeDataString(key)}"),
                cancellationToken
            );
            if (!response.IsSuccessStatusCode)
            {
                LogAlphaVantageStatus((int)response.StatusCode, what);
                return ServiceReply<T, AlphaVantageFailure>.Of(
                    (int)response.StatusCode switch
                    {
                        StatusCodes.Status401Unauthorized or StatusCodes.Status403Forbidden => AlphaVantageFailure.NotConfigured,
                        StatusCodes.Status429TooManyRequests => AlphaVantageFailure.RateLimited,
                        _ => AlphaVantageFailure.Unavailable,
                    }
                );
            }
            return await response.Content.ReadFromJsonAsync<T>(Wire, cancellationToken) is { } body
                ? ServiceReply<T, AlphaVantageFailure>.Of(body)
                : ServiceReply<T, AlphaVantageFailure>.Of(AlphaVantageFailure.Unavailable);
        }
        catch (Exception error)
            when (error is HttpRequestException or JsonException or OperationCanceledException && !cancellationToken.IsCancellationRequested
            )
        {
            LogAlphaVantageSilent(error.GetType().Name, what);
            return ServiceReply<T, AlphaVantageFailure>.Of(AlphaVantageFailure.Unavailable);
        }
    }

    private string? Logged(string? message, string what)
    {
        if (message is not null)
        {
            LogAlphaVantageMessage(what, message.Replace(options.Value.ApiKey.Trim(), "***", StringComparison.Ordinal));
        }
        return message;
    }

    private AlphaVantageFailure Empty(string? errorMessage, string? information, string? note, string what) =>
        Failure(errorMessage, Logged(information ?? note ?? errorMessage, what));

    private static AlphaVantageFailure Failure(string? errorMessage, string? message) =>
        message switch
        {
            null => AlphaVantageFailure.NotFound,
            _ when LimitWords.Any(word => message.Contains(word, StringComparison.OrdinalIgnoreCase)) => AlphaVantageFailure.RateLimited,
            _ when message.Contains("apikey", StringComparison.OrdinalIgnoreCase)
                    || message.Contains("API key", StringComparison.OrdinalIgnoreCase) => AlphaVantageFailure.NotConfigured,
            _ when errorMessage is not null => AlphaVantageFailure.NotFound,
            _ => AlphaVantageFailure.Unavailable,
        };

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Call transcripts and the analysts' consensus need an Alpha Vantage key: set AlphaVantage__ApiKey in .env (a free account at alphavantage.co gives one)"
    )]
    private partial void LogNoAlphaVantageKey();

    [LoggerMessage(Level = LogLevel.Warning, Message = "Alpha Vantage answered {What} with HTTP {Status}")]
    private partial void LogAlphaVantageStatus(int status, string what);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Alpha Vantage gave nothing for {What}: {Message}")]
    private partial void LogAlphaVantageMessage(string what, string message);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Alpha Vantage did not answer {What}: {Kind}")]
    private partial void LogAlphaVantageSilent(string kind, string what);
}
