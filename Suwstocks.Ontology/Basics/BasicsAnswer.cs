namespace Suwstocks.Ontology.Basics;

public sealed record BasicsAnswer(
    BasicsRule Rule,
    BasicsKind Kind,
    BasicsVerdict Verdict,
    BasicsGap? Gap,
    decimal? Measured,
    decimal? Compared,
    decimal? Earlier,
    DateOnly? EarlierOn,
    int? Position,
    string? From,
    string? To,
    BasicsVerdict? Previous
);
