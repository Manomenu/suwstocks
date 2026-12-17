using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Thesis;

namespace Suwstocks.Ontology.Threads;

public sealed record OpenThreadInput(
    long Event,
    string? Title,
    string? Summary,
    long? Assumption = null,
    AssumptionDraft? Proposal = null,
    AssumptionState? State = null,
    string? Reason = null
) : IActionInput;
