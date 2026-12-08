namespace Suwstocks.Ontology.Knowledge;

public static class RequiredFacts
{
    public static IReadOnlyList<Indicator> All { get; } =
    [
        Indicator.RevenueEnginePayer,
        Indicator.RevenueEngineOffering,
        Indicator.RevenueEngineShare,
        Indicator.RevenueEngineGrowth,
        .. IndicatorRule.InPart(FundamentalPart.Capital),
        .. IndicatorRule.InPart(FundamentalPart.Management),
    ];
}
