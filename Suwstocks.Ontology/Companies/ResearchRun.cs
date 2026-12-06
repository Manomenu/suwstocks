using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Companies;

public sealed record ResearchRun(
    long Id,
    string Ticker,
    ResearchState State,
    DateTimeOffset StartedAt,
    Actor StartedBy,
    DateTimeOffset? EndedAt,
    ResearchFailure? Failure,
    int Facts,
    int Events,
    int Documents,
    int News,
    int Searches,
    IReadOnlyList<ResearchAnswer> Questions,
    bool EverEnded,
    LookedBack? LookedBack
);
