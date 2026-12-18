namespace Suwstocks.Ontology.Thesis;

public sealed record ThesisEdit(string? Sentence, string? MarketBlind, IReadOnlyList<AssumptionEdit> Assumptions, StateEdit? State = null);
