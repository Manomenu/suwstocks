namespace Suwstocks.Twins.Finnhub;

internal sealed class FinnhubState(TimeProvider clock, int requestsPerMinute)
{
    private static readonly TimeSpan Minute = TimeSpan.FromMinutes(1);

    private readonly Lock gate = new();
    private readonly Queue<DateTimeOffset> lastMinute = new();
    private readonly List<FinnhubAsked> asked = [];

    public IReadOnlyList<FinnhubAsked> Asked
    {
        get
        {
            lock (gate)
            {
                return [.. asked];
            }
        }
    }

    public DateOnly Today => DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);

    internal bool Admit(string symbol, string? from)
    {
        lock (gate)
        {
            asked.Add(new FinnhubAsked(symbol, from));
            if (requestsPerMinute <= 0)
            {
                return true;
            }
            var now = clock.GetUtcNow();
            while (lastMinute.Count > 0 && lastMinute.Peek() <= now - Minute)
            {
                lastMinute.Dequeue();
            }
            if (lastMinute.Count >= requestsPerMinute)
            {
                return false;
            }
            lastMinute.Enqueue(now);
            return true;
        }
    }
}
