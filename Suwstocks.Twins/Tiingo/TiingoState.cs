using System.Collections.Concurrent;

namespace Suwstocks.Twins.Tiingo;

internal sealed class TiingoState(TimeProvider clock)
{
    private const decimal CalmSwing = 0.01m;

    private static readonly DateOnly FirstDay = new(2025, 1, 1);

    private static readonly HashSet<string> Listed = ["HLVD", "QRNT", "MRRW", "KSTL", "BRNK", "SPY", "AAPL"];

    private readonly ConcurrentDictionary<string, IReadOnlyList<TwinClose>> seeded = new(StringComparer.OrdinalIgnoreCase);

    public void Seed(TwinPrices prices) => seeded[prices.Ticker] = [.. prices.Closes.OrderBy(close => close.Date)];

    public void Forget() => seeded.Clear();

    public IReadOnlyList<TwinClose>? Closes(string ticker, DateOnly from, DateOnly to)
    {
        if (seeded.TryGetValue(ticker, out var closes))
        {
            return [.. closes.Where(close => close.Date >= from && close.Date <= to)];
        }
        return Listed.Contains(ticker.ToUpperInvariant())
            ? [.. Calm(ticker.ToUpperInvariant()).Where(close => close.Date >= from && close.Date <= to)]
            : null;
    }

    private IEnumerable<TwinClose> Calm(string ticker)
    {
        var yesterday = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime).AddDays(-1);
        var close = 100m;
        for (var day = FirstDay; day <= yesterday; day = day.AddDays(1))
        {
            if (day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
            {
                continue;
            }
            close = Math.Round(close * (1 + Swing(ticker, day)), 4);
            yield return new TwinClose(day, close);
        }
    }

    private static decimal Swing(string ticker, DateOnly day)
    {
        var hash = 2166136261u;
        foreach (var character in $"{ticker}{day.DayNumber}")
        {
            hash = unchecked((hash ^ character) * 16777619u);
        }
        var unit = hash % 20001u / 10000m;
        return (unit - 1m) * CalmSwing;
    }
}
