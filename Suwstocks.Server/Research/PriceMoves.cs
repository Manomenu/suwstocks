namespace Suwstocks.Server.Research;

internal static class PriceMoves
{
    public const int Sessions = 60;
    public const double Times = 3;

    public static IReadOnlyList<PriceMove> Unusual(IReadOnlyList<DailyClose> company, IReadOnlyList<DailyClose> market, DateOnly since)
    {
        var marketOn = market.ToDictionary(close => close.Day, close => close.AdjClose);
        var shared = company.Where(close => marketOn.ContainsKey(close.Day)).OrderBy(close => close.Day).ToList();
        List<PriceMove> days =
        [
            .. shared
                .Skip(1)
                .Select(
                    (close, index) =>
                        new PriceMove(
                            close.Day,
                            Change(shared[index].AdjClose, close.AdjClose),
                            Change(marketOn[shared[index].Day], marketOn[close.Day]),
                            0
                        )
                ),
        ];
        List<PriceMove> unusual = [];
        for (var index = Sessions; index < days.Count; index++)
        {
            var typical = Deviation([.. days.GetRange(index - Sessions, Sessions).Select(day => day.Excess)]);
            var day = days[index] with { Typical = typical };
            if (day.Day >= since && typical > 0 && Math.Abs(day.Excess) > Times * typical)
            {
                unusual.Add(day);
            }
        }
        return [.. unusual.OrderByDescending(move => Math.Abs(move.Excess))];
    }

    private static double Change(decimal before, decimal after) => before == 0 ? 0 : (double)((after - before) / before) * 100;

    private static double Deviation(List<double> values)
    {
        var mean = values.Average();
        return Math.Sqrt(values.Sum(value => (value - mean) * (value - mean)) / (values.Count - 1));
    }
}
