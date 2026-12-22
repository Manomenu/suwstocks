using Suwstocks.Ontology.Companies;

namespace Suwstocks.Server.Research;

internal sealed record ResearchQuestion(int Number, QuestionKind Kind, string? Subject, string Asked);
