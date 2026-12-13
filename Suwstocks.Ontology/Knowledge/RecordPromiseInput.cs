using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Knowledge;

public sealed record RecordPromiseInput(
    string Company,
    PromiseAuthor? Author,
    string? Words,
    PromiseTargetInput? Target,
    SourceInput? Source,
    DateOnly? Deadline = null,
    string? Reason = null
) : IActionInput;
