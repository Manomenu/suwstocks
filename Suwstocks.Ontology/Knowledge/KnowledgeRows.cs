namespace Suwstocks.Ontology.Knowledge;

internal sealed record KnowledgeRows(
    IReadOnlyList<SlotRow> Slots,
    IReadOnlyList<ObservationRow> Observations,
    IReadOnlyList<SourceRow> Sources,
    IReadOnlyList<PromiseRow> Promises,
    IReadOnlyList<SourceRow> PromiseSources
);
