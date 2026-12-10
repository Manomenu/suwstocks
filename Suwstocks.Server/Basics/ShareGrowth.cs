namespace Suwstocks.Server.Basics;

internal sealed record ShareGrowth(DateOnly From, DateOnly To, decimal Percent)
{
    public const int Years = 5;

    private const int ToleranceDays = 40;

    public static ShareGrowth? Of(IEnumerable<AnnualFact> diluted)
    {
        var filings = diluted
            .Where(fact => fact.Value > 0)
            .GroupBy(fact => fact.Accession)
            .Select(filing =>
                (
                    Filed: filing.Max(fact => fact.Filed),
                    Values: filing.GroupBy(fact => fact.End).ToDictionary(end => end.Key, end => end.Last().Value)
                )
            )
            .OrderByDescending(filing => filing.Filed)
            .ToList();
        if (filings.Count == 0)
        {
            return null;
        }
        var last = filings.SelectMany(filing => filing.Values.Keys).Max();
        var target = last.AddYears(-Years);
        var growth = 1m;
        var reached = last;
        while (reached.DayNumber > target.DayNumber + ToleranceDays)
        {
            if (Link(filings.Select(filing => filing.Values), reached, target) is not var (values, back))
            {
                return null;
            }
            growth *= values[reached] / values[back];
            reached = back;
        }
        return new ShareGrowth(reached, last, Math.Round((growth - 1) * 100, 2));
    }

    private static (Dictionary<DateOnly, decimal> Values, DateOnly Back)? Link(
        IEnumerable<Dictionary<DateOnly, decimal>> filings,
        DateOnly reached,
        DateOnly target
    ) =>
        filings
            .Where(values => values.ContainsKey(reached))
            .Select(values =>
                (
                    Values: values,
                    Back: values
                        .Keys.Where(end => end < reached && end.DayNumber >= target.DayNumber - ToleranceDays)
                        .DefaultIfEmpty(reached)
                        .Min()
                )
            )
            .Where(link => link.Back < reached)
            .Select(link => ((Dictionary<DateOnly, decimal> Values, DateOnly Back)?)link)
            .FirstOrDefault();
}
