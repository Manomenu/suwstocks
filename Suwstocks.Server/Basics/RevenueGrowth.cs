namespace Suwstocks.Server.Basics;

internal sealed record RevenueGrowth(DateOnly From, DateOnly To, decimal Percent)
{
    public const int Years = 3;

    private const int ToleranceDays = 40;

    public static RevenueGrowth? Of(IReadOnlyList<AnnualFact> revenue)
    {
        if (revenue.Count == 0)
        {
            return null;
        }
        var last = revenue[^1];
        var target = last.End.AddYears(-Years);
        var first = revenue.FirstOrDefault(fact => Math.Abs(fact.End.DayNumber - target.DayNumber) <= ToleranceDays);
        if (first is not { Value: > 0 } || last.Value <= 0)
        {
            return null;
        }
        var yearly = Math.Pow((double)(last.Value / first.Value), 1.0 / Years) - 1;
        return new RevenueGrowth(first.End, last.End, Math.Round((decimal)yearly * 100, 2));
    }
}
