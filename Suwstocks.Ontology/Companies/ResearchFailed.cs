namespace Suwstocks.Ontology.Companies;

public sealed record ResearchFailed(DateTimeOffset EndedAt, ResearchFailure Failure) : ResearchState;
