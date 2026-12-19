namespace Suwstocks.Ontology.Thesis;

public sealed record RejectedProposal(long Id, ThesisEdit Edit, string? Reason, long? Thread);
