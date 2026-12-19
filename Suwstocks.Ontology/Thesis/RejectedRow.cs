namespace Suwstocks.Ontology.Thesis;

public sealed record RejectedRow(long Id, string Edit, string? Reason, long? Thread);
