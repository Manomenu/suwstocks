namespace Suwstocks.Ontology.Basics;

public sealed record BasicsState(
    string Ticker,
    DateTimeOffset CheckedAt,
    string? Filing,
    DateOnly? BreakpointsOn,
    IReadOnlySet<BasicsRule> Answered,
    bool Interrupted
);
