using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace Suwstocks.Server.Research;

internal sealed partial class FinnhubClient(HttpClient http, IOptions<FinnhubOptions> options, ILogger<FinnhubClient> logger)
{
    private const string TokenHeader = "X-Finnhub-Token";

    public async Task<ServiceReply<IReadOnlyList<NewsItem>, NewsFailure>> CompanyNewsAsync(
        string ticker,
        DateOnly from,
        DateOnly to,
        CancellationToken cancellationToken
    )
    {
        if (options.Value.ApiKey.Trim().Length == 0)
        {
            LogNoFinnhubKey();
            return ServiceReply<IReadOnlyList<NewsItem>, NewsFailure>.Of(NewsFailure.NotConfigured);
        }
        var address = new Uri(
            new Uri(options.Value.BaseUrl),
            string.Create(
                CultureInfo.InvariantCulture,
                $"company-news?symbol={Uri.EscapeDataString(ticker.ToUpperInvariant())}&from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}"
            )
        );
        using var request = new HttpRequestMessage(HttpMethod.Get, address);
        request.Headers.Add(TokenHeader, options.Value.ApiKey);
        try
        {
            using var response = await http.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                LogFinnhubStatus((int)response.StatusCode, address.AbsolutePath);
                return ServiceReply<IReadOnlyList<NewsItem>, NewsFailure>.Of(
                    (int)response.StatusCode switch
                    {
                        StatusCodes.Status401Unauthorized or StatusCodes.Status403Forbidden => NewsFailure.NotConfigured,
                        StatusCodes.Status429TooManyRequests => NewsFailure.RateLimited,
                        _ => NewsFailure.Unavailable,
                    }
                );
            }
            var rows = await response.Content.ReadFromJsonAsync<List<FinnhubRow>>(JsonSerializerOptions.Web, cancellationToken) ?? [];
            return ServiceReply<IReadOnlyList<NewsItem>, NewsFailure>.Of([
                .. rows.Where(row => !string.IsNullOrWhiteSpace(row.Headline) && Uri.IsWellFormedUriString(row.Url, UriKind.Absolute))
                    .Select(row => new NewsItem(
                        DateTimeOffset.FromUnixTimeSeconds(row.Datetime),
                        row.Headline?.Trim() ?? "",
                        row.Summary?.Trim() ?? "",
                        row.Source?.Trim() ?? "",
                        new Uri(row.Url ?? "")
                    ))
                    .OrderByDescending(item => item.PublishedAt),
            ]);
        }
        catch (Exception error)
            when (error is HttpRequestException or JsonException or OperationCanceledException && !cancellationToken.IsCancellationRequested
            )
        {
            LogNoNews(error.GetType().Name, address.AbsolutePath);
            return ServiceReply<IReadOnlyList<NewsItem>, NewsFailure>.Of(NewsFailure.Unavailable);
        }
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "News need a Finnhub key: set Finnhub__ApiKey in .env (a free account at finnhub.io gives one)"
    )]
    private partial void LogNoFinnhubKey();

    [LoggerMessage(Level = LogLevel.Warning, Message = "Finnhub answered {Path} with HTTP {Status}")]
    private partial void LogFinnhubStatus(int status, string path);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Finnhub did not answer {Path}: {Kind}")]
    private partial void LogNoNews(string kind, string path);
}
