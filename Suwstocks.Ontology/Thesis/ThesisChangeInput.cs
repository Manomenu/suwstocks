using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Thesis;

public sealed record ThesisChangeInput(
    string Company,
    string? Sentence = null,
    string? MarketBlind = null,
    IReadOnlyList<AssumptionChange>? Assumptions = null,
    string? Reason = null
) : IActionInput;
