namespace Suwstocks.Ontology.Thesis;

public sealed record StateChange(long Assumption, string Claim, AssumptionState State, long? Event, string? EventTitle);
