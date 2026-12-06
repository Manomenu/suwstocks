namespace Suwstocks.Twins.Finnhub;

internal sealed class FinnhubState(TimeProvider clock, int requestsPerMinute)
{
    private static readonly TimeSpan Minute = TimeSpan.FromMinutes(1);

    private readonly Lock gate = new();
    private readonly Queue<DateTimeOffset> lastMinute = new();
    private readonly List<string> asked = [];

    public IReadOnlyList<string> Asked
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

    internal bool Admit(string symbol)
    {
        lock (gate)
        {
            asked.Add(symbol);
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
