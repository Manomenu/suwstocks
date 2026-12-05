using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Knowledge;

public sealed record RecordObservationInput(
    string Company,
    Indicator? Indicator,
    ObservationValue Value,
    SourceInput? Source,
    SlotSubject? Subject = null,
    string? Period = null,
    string? Reason = null
) : IActionInput;
