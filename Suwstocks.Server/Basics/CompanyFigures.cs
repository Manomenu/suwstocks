using Suwstocks.Server.Research;

namespace Suwstocks.Server.Basics;

internal static class CompanyFigures
{
    private const int ShortestYearDays = 350;

    private const int LongestYearDays = 380;

    public static IReadOnlyList<AnnualFact> Diluted(SecCompanyFacts facts) =>
        facts.Facts.TryGetValue("us-gaap", out var taxonomy)
        && taxonomy.TryGetValue("WeightedAverageNumberOfDilutedSharesOutstanding", out var found)
        && found.Units.TryGetValue("shares", out var values)
            ?
            [
                .. values
                    .Where(fact =>
                        fact.Form.StartsWith("10-K", StringComparison.Ordinal)
                        && fact.Start is { } start
                        && fact.End.DayNumber - start.DayNumber is >= ShortestYearDays and <= LongestYearDays
                    )
                    .Select(fact => new AnnualFact(fact.End, fact.Value, fact.AccessionNumber, fact.Filed)),
            ]
            : [];
}
