using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Knowledge;

public sealed record SplitEventInput(
    long Event,
    IReadOnlyList<long> Sources,
    EventKind? Kind,
    string Title,
    DateOnly OccurredOn,
    string? Reason = null
) : IActionInput;
