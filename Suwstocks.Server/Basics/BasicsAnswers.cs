using Suwstocks.Ontology.Basics;
using Suwstocks.Server.Research;

namespace Suwstocks.Server.Basics;

internal static class BasicsAnswers
{
    public static BasicsAnswerInput Issuance(SecCompanyFacts facts, IssuanceBreakpoints? breakpoints)
    {
        if (ShareGrowth.Of(CompanyFigures.Diluted(facts)) is not { } growth)
        {
            return BasicsAnswerInput.Missing(BasicsRule.ShareIssuance, BasicsGap.ShortShareHistory);
        }
        if (breakpoints is null)
        {
            return BasicsAnswerInput.Missing(BasicsRule.ShareIssuance, BasicsGap.BreakpointsPending);
        }
        var line = breakpoints.Quantiles[IssuanceBreakpoints.TopDecile];
        return new BasicsAnswerInput(
            BasicsRule.ShareIssuance,
            growth.Percent > line ? BasicsVerdict.Flag : BasicsVerdict.NoFlag,
            Measured: growth.Percent,
            Compared: line,
            Position: breakpoints.PositionOf(growth.Percent),
            From: Iso(growth.From),
            To: Iso(growth.To)
        );
    }

    private static string Iso(DateOnly day) => day.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
}
