using Microsoft.Extensions.Options;

namespace Suwstocks.Server.Logos;

internal sealed class RecentLogos(IOptions<LogoOptions> options)
{
    private readonly Lock gate = new();
    private readonly LinkedList<(string Ticker, byte[]? Png)> byUse = new();
    private readonly Dictionary<string, LinkedListNode<(string Ticker, byte[]? Png)>> byTicker = [];

    public bool TryGet(string ticker, out byte[]? png)
    {
        lock (gate)
        {
            if (!byTicker.TryGetValue(ticker, out var node))
            {
                png = null;
                return false;
            }
            byUse.Remove(node);
            byUse.AddFirst(node);
            png = node.Value.Png;
            return true;
        }
    }

    public void Keep(string ticker, byte[]? png)
    {
        lock (gate)
        {
            if (byTicker.Remove(ticker, out var old))
            {
                byUse.Remove(old);
            }
            byTicker[ticker] = byUse.AddFirst((ticker, png));
            if (byUse.Last is { } oldest && byUse.Count > options.Value.Kept)
            {
                byUse.RemoveLast();
                byTicker.Remove(oldest.Value.Ticker);
            }
        }
    }
}
