using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Basics;

public sealed record BasicsAnswerRow(
    string Company,
    string Rule,
    string Verdict,
    string? Gap,
    decimal? Measured,
    decimal? Compared,
    decimal? Earlier,
    DateOnly? EarlierOn,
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
            BasicsKinds.Of(rule),
            verdict,
            Gap is null ? null : KebabCase.Parse<BasicsGap>(Gap),
            Measured,
            Compared,
            Earlier,
            EarlierOn,
            Position,
            PeriodFrom,
            PeriodTo,
            previous == verdict ? null : previous
        );
    }
}
