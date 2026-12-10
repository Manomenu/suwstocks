using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Options;
using Suwstocks.Server.Research;

namespace Suwstocks.Server.Basics;

internal sealed partial class AlphaVantageClient(
    HttpClient http,
    ForecastPace pace,
    IOptions<AlphaVantageOptions> options,
    ILogger<AlphaVantageClient> logger
)
{
    public const string FiscalYear = "fiscal year";

    public async Task<ServiceReply<IReadOnlyList<EarningsEstimate>, ForecastFailure>> FiscalYearsAsync(
        string ticker,
        CancellationToken cancellationToken
    )
    {
        if (options.Value.ApiKey.Trim().Length == 0)
        {
            LogNoAlphaVantageKey();
            return ServiceReply<IReadOnlyList<EarningsEstimate>, ForecastFailure>.Of(ForecastFailure.NotConfigured);
        }
        var address = new Uri(
            new Uri(options.Value.BaseUrl),
            $"query?function=EARNINGS_ESTIMATES&symbol={Uri.EscapeDataString(ticker)}&apikey={Uri.EscapeDataString(options.Value.ApiKey)}"
        );
        try
        {
            await pace.WaitAsync(cancellationToken);
            using var response = await http.GetAsync(address, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                LogAlphaVantageStatus((int)response.StatusCode, ticker);
                return ServiceReply<IReadOnlyList<EarningsEstimate>, ForecastFailure>.Of(ForecastFailure.Unavailable);
            }
            var answer = await response.Content.ReadFromJsonAsync<AlphaVantageAnswer>(JsonSerializerOptions.Web, cancellationToken);
            if (answer?.Error is { } error)
            {
                LogAlphaVantageRefused(ticker, error);
                return ServiceReply<IReadOnlyList<EarningsEstimate>, ForecastFailure>.Of(ForecastFailure.NotConfigured);
            }
            if ((answer?.Information ?? answer?.Note) is { } limit)
            {
                LogAlphaVantageRefused(ticker, limit);
                return ServiceReply<IReadOnlyList<EarningsEstimate>, ForecastFailure>.Of(ForecastFailure.RateLimited);
            }
            return ServiceReply<IReadOnlyList<EarningsEstimate>, ForecastFailure>.Of([.. (answer?.Estimates ?? []).SelectMany(Estimate)]);
        }
        catch (Exception error)
            when (error is HttpRequestException or JsonException or OperationCanceledException && !cancellationToken.IsCancellationRequested
            )
        {
            LogAlphaVantageNoAnswer(error.GetType().Name, ticker);
            return ServiceReply<IReadOnlyList<EarningsEstimate>, ForecastFailure>.Of(ForecastFailure.Unavailable);
        }
    }

    private static IEnumerable<EarningsEstimate> Estimate(AlphaVantageRow row)
    {
        if (
            row.Horizon == FiscalYear
            && DateOnly.TryParse(row.Date, CultureInfo.InvariantCulture, out var end)
            && Number(row.Average) is { } average
        )
        {
            yield return new EarningsEstimate(
                end,
                average,
                Number(row.AverageNinetyDaysAgo) is { } earlier and not 0 ? earlier : null,
                (int)(Number(row.Analysts) ?? 0)
            );
        }
    }

    private static decimal? Number(string? text) =>
        decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var number) ? number : null;

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Analysts' forecasts need an Alpha Vantage key: set AlphaVantage__ApiKey in .env (a free key at alphavantage.co)"
    )]
    private partial void LogNoAlphaVantageKey();

    [LoggerMessage(Level = LogLevel.Warning, Message = "Alpha Vantage answered the forecasts of {Ticker} with HTTP {Status}")]
    private partial void LogAlphaVantageStatus(int status, string ticker);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Alpha Vantage refused the forecasts of {Ticker}: {Message}")]
    private partial void LogAlphaVantageRefused(string ticker, string message);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Alpha Vantage did not answer the forecasts of {Ticker}: {Kind}")]
    private partial void LogAlphaVantageNoAnswer(string kind, string ticker);
}
