namespace Suwstocks.Ontology.Thesis;

public sealed record ThesisProposal(long Id, DateTimeOffset ProposedAt, ThesisEdit Edit, string? Reason);
