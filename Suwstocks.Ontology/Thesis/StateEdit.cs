namespace Suwstocks.Ontology.Thesis;

public sealed record StateEdit(
    long Assumption,
    string Claim,
    AssumptionState State,
    IReadOnlyList<long> Events,
    ThresholdCrossing? Crossing = null
);
