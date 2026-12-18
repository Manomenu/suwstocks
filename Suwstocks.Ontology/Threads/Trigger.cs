using Suwstocks.Ontology.Thesis;

namespace Suwstocks.Ontology.Threads;

public sealed record Trigger(
    long Assumption,
    long Event,
    string Title,
    DateOnly OccurredOn,
    VerdictKind Verdict,
    TriggerOutcome Outcome,
    AssumptionState? State
);
