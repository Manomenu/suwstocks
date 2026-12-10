namespace Suwstocks.Ontology.Basics;

public sealed record BasicsAnswerInput(
    BasicsRule Rule,
    BasicsVerdict Verdict,
    BasicsGap? Gap = null,
    decimal? Measured = null,
    decimal? Compared = null,
    decimal? Earlier = null,
    DateOnly? EarlierOn = null,
    int? Position = null,
    string? From = null,
    string? To = null
)
{
    public static BasicsAnswerInput Missing(BasicsRule rule, BasicsGap gap) => new(rule, BasicsVerdict.NoData, gap);
}
