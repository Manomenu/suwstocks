using System.Diagnostics;

namespace Suwstocks.Ontology.Basics;

public static class BasicsKinds
{
    public static BasicsKind Of(BasicsRule rule) =>
        rule switch
        {
            BasicsRule.NotMicrocap or BasicsRule.RevenueGrowing or BasicsRule.ForecastsRaised => BasicsKind.Style,
            BasicsRule.ShareIssuance => BasicsKind.Flag,
            _ => throw new UnreachableException($"The rule {rule} has no kind: say whether it is a style condition or a flag."),
        };

    public static bool Fits(BasicsRule rule, BasicsVerdict verdict) =>
        verdict == BasicsVerdict.NoData
        || Of(rule) switch
        {
            BasicsKind.Style => verdict is BasicsVerdict.Fits or BasicsVerdict.DoesNotFit,
            BasicsKind.Flag => verdict is BasicsVerdict.Flag or BasicsVerdict.NoFlag,
            _ => false,
        };
}
