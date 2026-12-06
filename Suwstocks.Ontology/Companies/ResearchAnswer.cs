namespace Suwstocks.Ontology.Companies;

public sealed record ResearchAnswer(QuestionKind Kind, string? Subject, bool Found, string? Answer);
