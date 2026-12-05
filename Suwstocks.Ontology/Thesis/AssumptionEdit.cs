namespace Suwstocks.Ontology.Thesis;

public sealed record AssumptionEdit(
    AssumptionChangeKind Change,
    long? Assumption,
    long? Replaced,
    string Claim,
    AssumptionDraft? Draft,
    IReadOnlyList<long> Facts,
    IReadOnlyList<long> Events
);
