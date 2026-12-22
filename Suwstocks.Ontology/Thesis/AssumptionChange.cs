namespace Suwstocks.Ontology.Thesis;

public sealed record AssumptionChange(
    AssumptionChangeKind? Change,
    long? Assumption = null,
    AssumptionDraft? Draft = null,
    IReadOnlyList<long>? Facts = null,
    IReadOnlyList<long>? Events = null
);
