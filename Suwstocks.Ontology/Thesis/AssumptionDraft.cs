namespace Suwstocks.Ontology.Thesis;

public sealed record AssumptionDraft(
    AssumptionKind? Kind,
    string? Claim,
    AssumptionWatch? Watch,
    string? Threshold,
    string? Horizon,
    NumericThreshold? NumericThreshold = null
);
