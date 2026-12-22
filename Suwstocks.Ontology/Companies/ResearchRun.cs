using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Companies;

public sealed record ResearchRun(
    long Id,
    string Ticker,
    ResearchState State,
    DateTimeOffset StartedAt,
    Actor StartedBy,
    int Facts,
    int Events,
    int Documents,
    int News,
    int Searches,
    bool SearchUnavailable,
    IReadOnlyList<ResearchAnswer> Questions,
    bool EverEnded
);
