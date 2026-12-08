namespace Suwstocks.Ontology.Knowledge;

public static class RequiredFacts
{
    public static IReadOnlyList<Indicator> All { get; } =
    [
        Indicator.RevenueEnginePayer,
        Indicator.RevenueEngineOffering,
        Indicator.RevenueEngineShare,
        Indicator.RevenueEngineGrowth,
        Indicator.SharesOutstanding,
        Indicator.NetDebt,
        Indicator.CashReturned,
        Indicator.AcquisitionSpending,
        .. IndicatorRule.InPart(FundamentalPart.Management),
    ];
}
