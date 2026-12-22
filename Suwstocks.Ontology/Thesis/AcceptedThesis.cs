namespace Suwstocks.Ontology.Thesis;

public sealed record AcceptedThesis(string Sentence, string? MarketBlind) : ThesisStatus;
