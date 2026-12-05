using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.Options;
using Suwstocks.Ontology.Companies;

namespace Suwstocks.Server.Research;

internal sealed partial class TiingoClient(HttpClient http, IOptions<TiingoOptions> options, ILogger<TiingoClient> logger)
{
    public const string Market = "SPY";

    public Uri PricesAddress(string ticker, DateOnly from, DateOnly to) =>
        new(
            new Uri(options.Value.BaseUrl),
            string.Create(
                CultureInfo.InvariantCulture,
                $"tiingo/daily/{Uri.EscapeDataString(ticker.ToLowerInvariant())}/prices?startDate={from:yyyy-MM-dd}&endDate={to:yyyy-MM-dd}"
            )
        );

    public Task<ServiceReply<IReadOnlyList<DailyClose>, PriceFailure>> DailyAsync(
        Ticker ticker,
        DateOnly from,
        DateOnly to,
        CancellationToken cancellationToken
    ) => DailyAsync(ticker.Value, from, to, cancellationToken);

    public async Task<ServiceReply<IReadOnlyList<DailyClose>, PriceFailure>> DailyAsync(
        string ticker,
        DateOnly from,
        DateOnly to,
        CancellationToken cancellationToken
    )
    {
        if (options.Value.ApiKey.Trim().Length == 0)
        {
            LogNoTiingoKey();
            return ServiceReply<IReadOnlyList<DailyClose>, PriceFailure>.Of(PriceFailure.NotConfigured);
        }
        var address = PricesAddress(ticker, from, to);
        using var request = new HttpRequestMessage(HttpMethod.Get, address);
        request.Headers.Authorization = new AuthenticationHeaderValue("Token", options.Value.ApiKey);
        try
        {
            using var response = await http.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                LogTiingoStatus((int)response.StatusCode, address.AbsolutePath);
                return ServiceReply<IReadOnlyList<DailyClose>, PriceFailure>.Of(
                    (int)response.StatusCode switch
                    {
                        StatusCodes.Status401Unauthorized or StatusCodes.Status403Forbidden => PriceFailure.NotConfigured,
                        StatusCodes.Status404NotFound => PriceFailure.UnknownTicker,
                        StatusCodes.Status429TooManyRequests => PriceFailure.RateLimited,
                        _ => PriceFailure.Unavailable,
                    }
                );
            }
            var rows = await response.Content.ReadFromJsonAsync<List<TiingoRow>>(JsonSerializerOptions.Web, cancellationToken) ?? [];
            return ServiceReply<IReadOnlyList<DailyClose>, PriceFailure>.Of([
                .. rows.Select(row => new DailyClose(DateOnly.FromDateTime(row.Date.UtcDateTime), row.AdjClose))
                    .OrderBy(close => close.Day),
            ]);
        }
        catch (Exception error)
            when (error is HttpRequestException or JsonException or OperationCanceledException && !cancellationToken.IsCancellationRequested
            )
        {
            LogNoPrices(error.GetType().Name, address.AbsolutePath);
            return ServiceReply<IReadOnlyList<DailyClose>, PriceFailure>.Of(PriceFailure.Unavailable);
        }
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Prices need a Tiingo key: set Tiingo__ApiKey in .env (a free account at tiingo.com gives one)"
    )]
    private partial void LogNoTiingoKey();

    [LoggerMessage(Level = LogLevel.Warning, Message = "Tiingo answered {Path} with HTTP {Status}")]
    private partial void LogTiingoStatus(int status, string path);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Tiingo did not answer {Path}: {Kind}")]
    private partial void LogNoPrices(string kind, string path);
}
