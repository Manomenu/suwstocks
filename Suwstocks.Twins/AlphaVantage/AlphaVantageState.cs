using System.Collections.Concurrent;

namespace Suwstocks.Twins.AlphaVantage;

internal sealed class AlphaVantageState(TimeProvider clock, int requestsPerDay)
{
    private readonly Lock gate = new();
    private readonly List<AlphaVantageAsked> asked = [];
    private readonly Dictionary<(string Key, DateOnly Day), int> used = [];
    private readonly ConcurrentDictionary<string, IReadOnlyList<TwinEstimate>> seeded = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<AlphaVantageAsked> Asked
    {
        get
        {
            lock (gate)
            {
                return [.. asked];
            }
        }
    }

    public void Seed(TwinEstimates estimates) => seeded[estimates.Symbol] = estimates.Estimates;

    public IReadOnlyList<TwinEstimate>? Estimates(string symbol) => seeded.TryGetValue(symbol, out var found) ? found : null;

    internal bool Admit(string key, string symbol, string? quarter)
    {
        lock (gate)
        {
            asked.Add(new AlphaVantageAsked(symbol, quarter));
            if (requestsPerDay <= 0)
            {
                return true;
            }
            var today = (key, DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime));
            var count = used.GetValueOrDefault(today);
            if (count >= requestsPerDay)
            {
                return false;
            }
            used[today] = count + 1;
            return true;
        }
    }
}
