using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Thesis;

namespace Suwstocks.Ontology.Threads;

public sealed record ExtendThreadInput(
    long Thread,
    long Event,
    string? Summary,
    AssumptionDraft? Proposal = null,
    AssumptionState? State = null,
    string? Reason = null
) : IActionInput;
