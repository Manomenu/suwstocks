namespace Suwstocks.Ontology.Thesis;

public sealed record Assumption(
    long Id,
    AssumptionKind Kind,
    string Claim,
    AssumptionWatch Watch,
    string Threshold,
    string Horizon,
    AssumptionState State,
    NumericThreshold? NumericThreshold
);
