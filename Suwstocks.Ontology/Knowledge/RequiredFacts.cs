namespace Suwstocks.Ontology.Knowledge;

public static class RequiredFacts
{
    public static IReadOnlyList<Indicator> Capital { get; } =
    [Indicator.SharesOutstanding, Indicator.NetDebt, Indicator.CashReturned, Indicator.AcquisitionSpending];

    public static IReadOnlyList<Indicator> Management { get; } = IndicatorRule.InPart(FundamentalPart.Management);

    public static IReadOnlyList<Indicator> All { get; } =
    [
        Indicator.RevenueEnginePayer,
        Indicator.RevenueEngineOffering,
        Indicator.RevenueEngineShare,
        Indicator.RevenueEngineGrowth,
        .. Capital,
        .. Management,
    ];
}
