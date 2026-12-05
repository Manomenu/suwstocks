namespace Suwstocks.Ontology.Knowledge;

public sealed record Observation(
    long Id,
    ObservationValue Value,
    ObservationStatus Status,
    DateTimeOffset RecordedAt,
    IReadOnlyList<Source> Sources
);
