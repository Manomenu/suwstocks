using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Knowledge;

public sealed record RecordEventInput(
    string Company,
    SourceInput? Source,
    long? Event = null,
    EventKind? Kind = null,
    string? Title = null,
    DateOnly? OccurredOn = null,
    string? Reason = null,
    long? Cause = null
) : IActionInput;
