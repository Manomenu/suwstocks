using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Suwstocks.Ontology.Companies;

namespace Suwstocks.Server.Logos;

internal sealed partial class LogoClient(HttpClient http, IOptions<LogoOptions> options, IMemoryCache cache, ILogger<LogoClient> logger)
{
    private static readonly TimeSpan Kept = TimeSpan.FromDays(1);

    public async Task<byte[]?> ReadAsync(Ticker ticker, CancellationToken cancellationToken)
    {
        var key = (nameof(LogoClient), ticker.Value);
        if (cache.TryGetValue(key, out Logo? kept) && kept is not null)
        {
            return kept.Png;
        }
        var logo = await FetchAsync(ticker, cancellationToken);
        if (logo is not null)
        {
            cache.Set(key, logo, Kept);
        }
        return logo?.Png;
    }

    private async Task<Logo?> FetchAsync(Ticker ticker, CancellationToken cancellationToken)
    {
        var address = new Uri(new Uri(options.Value.BaseUrl), $"ticker/{Uri.EscapeDataString(ticker.Value)}.png");
        try
        {
            using var response = await http.GetAsync(address, cancellationToken);
            if (response.IsSuccessStatusCode && response.Content.Headers.ContentType?.MediaType == "image/png")
            {
                return new Logo(await response.Content.ReadAsByteArrayAsync(cancellationToken));
            }
            if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
            {
                return new Logo(null);
            }
            LogLogoStatus((int)response.StatusCode, address.AbsolutePath);
            return null;
        }
        catch (Exception error)
            when (error is HttpRequestException or OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            LogNoLogo(error.GetType().Name, address.AbsolutePath);
            return null;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The logo service answered {Path} with HTTP {Status}")]
    private partial void LogLogoStatus(int status, string path);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The logo service did not answer {Path}: {Kind}")]
    private partial void LogNoLogo(string kind, string path);

    private sealed record Logo(byte[]? Png);
}
