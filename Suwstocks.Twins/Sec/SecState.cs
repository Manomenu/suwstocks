using System.Collections.Concurrent;

namespace Suwstocks.Twins.Sec;

internal sealed class SecState(TimeProvider clock, int requestsPerSecond)
{
    public static readonly TimeSpan Block = TimeSpan.FromMinutes(10);

    private readonly Lock gate = new();
    private readonly ConcurrentDictionary<string, TwinInsiderFiling> insiderFilings = new(StringComparer.Ordinal);
    private readonly Queue<DateTimeOffset> lastSecond = new();
    private int requestCount;
    private DateTimeOffset blockedUntil = DateTimeOffset.MinValue;

    public int RequestCount => Volatile.Read(ref requestCount);

    public bool Throttled
    {
        get
        {
            lock (gate)
            {
                return clock.GetUtcNow() < blockedUntil;
            }
        }
    }

    public SecState Throttle()
    {
        lock (gate)
        {
            blockedUntil = DateTimeOffset.MaxValue;
        }
        return this;
    }

    public void Seed(TwinInsiderFiling filing) => insiderFilings[filing.Accession] = filing;

    public void ForgetInsiderFilings() => insiderFilings.Clear();

    public IReadOnlyList<TwinInsiderFiling> InsiderFilingsOf(long cik) =>
        [.. insiderFilings.Values.Where(filing => filing.Cik == cik).OrderByDescending(filing => filing.FiledOn)];

    internal void CountRequest()
    {
        lock (gate)
        {
            requestCount++;
            if (requestsPerSecond <= 0)
            {
                return;
            }
            var now = clock.GetUtcNow();
            while (lastSecond.Count > 0 && lastSecond.Peek() <= now - TimeSpan.FromSeconds(1))
            {
                lastSecond.Dequeue();
            }
            lastSecond.Enqueue(now);
            if (lastSecond.Count > requestsPerSecond && now + Block > blockedUntil)
            {
                blockedUntil = now + Block;
            }
        }
    }
}
