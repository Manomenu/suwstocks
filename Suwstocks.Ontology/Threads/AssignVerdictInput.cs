using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Thesis;

namespace Suwstocks.Ontology.Threads;

public sealed record AssignVerdictInput(
    long Event,
    VerdictKind? Verdict,
    long? Assumption = null,
    AssumptionDraft? Proposal = null,
    string? Reason = null
) : IActionInput;
