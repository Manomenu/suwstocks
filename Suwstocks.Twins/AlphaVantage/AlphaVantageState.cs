using System.Collections.Concurrent;

namespace Suwstocks.Twins.AlphaVantage;

internal sealed class AlphaVantageState
{
    private readonly ConcurrentDictionary<string, IReadOnlyList<TwinEstimate>> seeded = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentQueue<string> asked = new();

    public IReadOnlyList<string> Asked => [.. asked];

    public void Seed(TwinEstimates estimates) => seeded[estimates.Symbol] = estimates.Estimates;

    public IReadOnlyList<TwinEstimate>? Estimates(string symbol)
    {
        asked.Enqueue(symbol.ToUpperInvariant());
        return seeded.TryGetValue(symbol, out var found) ? found : null;
    }
}
