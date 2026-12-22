using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Knowledge;

namespace Suwstocks.Ontology.Threads;

public sealed record ThreadEntry(
    long Id,
    long Event,
    string Title,
    EventKind Kind,
    DateOnly OccurredOn,
    IReadOnlyList<Source> Sources,
    VerdictKind? Verdict,
    string Summary,
    Actor By,
    DateTimeOffset At
);
