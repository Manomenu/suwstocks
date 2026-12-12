using System.Diagnostics;
using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Basics;

public sealed record BasicsAnswerRow(
    string Company,
    string Rule,
    string Verdict,
    string? Gap,
    decimal? Measured,
    decimal? Compared,
    int? Position,
    string? PeriodFrom,
    string? PeriodTo,
    string? Previous
)
{
    internal BasicsAnswer ToAnswer()
    {
        var rule = KebabCase.Parse<BasicsRule>(Rule);
        var verdict = KebabCase.Parse<BasicsVerdict>(Verdict);
        var previous = Previous is null ? (BasicsVerdict?)null : KebabCase.Parse<BasicsVerdict>(Previous);
        return new BasicsAnswer(
            rule,
            verdict,
            Gap is null ? null : KebabCase.Parse<BasicsGap>(Gap),
            Measured,
            Compared,
            Position,
            FlagFromOf(rule),
            PeriodFrom,
            PeriodTo,
            previous == verdict ? null : previous
        );
    }

    private static int FlagFromOf(BasicsRule rule) =>
        rule switch
        {
            BasicsRule.ShareIssuance => IssuanceBreakpoints.TopDecile,
            _ => throw new UnreachableException($"The rule {rule} has no position its flag starts from: say which."),
        };
}
