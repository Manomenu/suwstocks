namespace Suwstocks.Ontology.Knowledge;

public static class RequiredFacts
{
    public static IReadOnlyList<Indicator> All { get; } =
    [
        .. IndicatorRule.InPart(FundamentalPart.RevenueEngine),
        .. IndicatorRule.InPart(FundamentalPart.Capital),
        .. IndicatorRule.InPart(FundamentalPart.Management),
    ];
}
