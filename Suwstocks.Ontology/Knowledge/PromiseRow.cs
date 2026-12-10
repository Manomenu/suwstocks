using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Knowledge;

public sealed record PromiseRow(
    long Id,
    string Indicator,
    string? Subject,
    string? Period,
    string? Stage,
    decimal? Low,
    decimal? High,
    string AuthorKind,
    string Author,
    string Words,
    DateOnly? Deadline
)
{
    internal const string Columns = """
        p.id, p.indicator, coalesce(p.subject, f.name) AS subject, p.period, p.stage, p.low, p.high,
        p.author_kind AS AuthorKind, p.author, p.words, p.deadline
        """;

    internal PromiseTarget Target
    {
        get
        {
            var indicator = KebabCase.Parse<Indicator>(Indicator);
            return new PromiseTarget(
                indicator,
                IndicatorRule.Of(indicator).Kind,
                Subject,
                Period,
                Stage is null ? null : KebabCase.Parse<InitiativeStage>(Stage),
                Low,
                High
            );
        }
    }
}
