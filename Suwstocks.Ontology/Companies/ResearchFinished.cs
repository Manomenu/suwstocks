namespace Suwstocks.Ontology.Companies;

public sealed record ResearchFinished(DateTimeOffset EndedAt, LookedBack? LookedBack) : ResearchState;
