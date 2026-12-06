namespace Suwstocks.Ontology.Thesis;

internal sealed record PlannedAssumption(
    AssumptionChangeKind Change,
    AssumptionRow? Target,
    CheckedDraft? Draft,
    IReadOnlyList<long> Facts,
    IReadOnlyList<long> Events
);
