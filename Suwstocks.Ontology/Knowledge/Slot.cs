namespace Suwstocks.Ontology.Knowledge;

public sealed record Slot(long? Id, Indicator Indicator, ValueKind Kind, string? Period, IReadOnlyList<Observation> Observations);
