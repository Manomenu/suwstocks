using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Thesis;

public sealed record ChangeAssumptionStateInput(long Assumption, AssumptionState? State, long? Event = null, string? Reason = null)
    : IActionInput;
