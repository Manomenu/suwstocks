namespace Suwstocks.Ontology.Basics;

public sealed record BasicsAnswer(
    BasicsRule Rule,
    BasicsVerdict Verdict,
    BasicsGap? Gap,
    decimal? Measured,
    decimal? Compared,
    int? Position,
    string? From,
    string? To,
    BasicsVerdict? Previous
);
