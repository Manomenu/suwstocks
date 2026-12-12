using Suwstocks.Server.Research;

namespace Suwstocks.Server.Basics;

internal static class CompanyFigures
{
    public const string DilutedShares = "WeightedAverageNumberOfDilutedSharesOutstanding";

    private const string UsGaap = "us-gaap";

    private const int ShortestYearDays = 350;

    private const int LongestYearDays = 380;

    public static IReadOnlyList<AnnualFact> Diluted(SecCompanyFacts facts) => [.. Annual(facts, DilutedShares, "shares")];

    public static IEnumerable<AnnualFact> Annual(IEnumerable<SecFact> facts) =>
        facts
            .Where(fact =>
                fact.Form.StartsWith("10-K", StringComparison.Ordinal)
                && fact.Start is { } start
                && fact.End.DayNumber - start.DayNumber is >= ShortestYearDays and <= LongestYearDays
            )
            .Select(fact => new AnnualFact(fact.End, fact.Value, fact.AccessionNumber, fact.Filed));

    private static IEnumerable<AnnualFact> Annual(SecCompanyFacts facts, string concept, string unit) =>
        facts.Facts.TryGetValue(UsGaap, out var taxonomy)
        && taxonomy.TryGetValue(concept, out var found)
        && found.Units.TryGetValue(unit, out var values)
            ? Annual(values)
            : [];
}
