using Suwstocks.Server.Research;

namespace Suwstocks.Server.Basics;

internal static class CompanyFigures
{
    public const string DilutedShares = "WeightedAverageNumberOfDilutedSharesOutstanding";

    private const string UsGaap = "us-gaap";

    private const int ShortestYearDays = 350;

    private const int LongestYearDays = 380;

    private static readonly string[] RevenueConcepts =
    [
        "Revenues",
        "RevenueFromContractWithCustomerExcludingAssessedTax",
        "RevenueFromContractWithCustomerIncludingAssessedTax",
        "SalesRevenueNet",
    ];

    public static IReadOnlyList<AnnualFact> Revenue(SecCompanyFacts facts) =>
        [
            .. RevenueConcepts
                .SelectMany(concept => Annual(facts, concept, "USD"))
                .GroupBy(fact => fact.End)
                .Select(period => period.MaxBy(fact => fact.Filed) ?? period.First())
                .OrderBy(fact => fact.End),
        ];

    public static IReadOnlyList<AnnualFact> Diluted(SecCompanyFacts facts) => [.. Annual(facts, DilutedShares, "shares")];

    public static decimal? SharesOutstanding(SecCompanyFacts facts) =>
        Instants(facts, "dei", "EntityCommonStockSharesOutstanding") ?? Instants(facts, UsGaap, "CommonStockSharesOutstanding");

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

    private static decimal? Instants(SecCompanyFacts facts, string taxonomyName, string concept) =>
        facts.Facts.TryGetValue(taxonomyName, out var taxonomy)
        && taxonomy.TryGetValue(concept, out var found)
        && found.Units.TryGetValue("shares", out var values)
        && values.MaxBy(fact => (fact.End, fact.Filed)) is { Value: > 0 } latest
            ? latest.Value
            : null;
}
