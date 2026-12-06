using Suwstocks.Ontology.Thesis;

namespace Suwstocks.Ontology.Threads;

public sealed record ReadingThread(
    string Title,
    string Summary,
    VerdictKind? Verdict,
    long? Assumption,
    long? Proposal,
    string? Claim,
    AssumptionState? State,
    int Sources
);
