using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Knowledge;

public sealed record KeepTranscriptInput(
    string Company,
    string Quarter,
    Uri Url,
    IReadOnlyList<StatementInput> Statements,
    string? Reason = null
) : IActionInput;
