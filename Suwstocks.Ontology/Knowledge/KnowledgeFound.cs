namespace Suwstocks.Ontology.Knowledge;

public sealed record KnowledgeFound(IReadOnlyList<FoundFact> Facts, IReadOnlyList<FoundEvent> Events);
