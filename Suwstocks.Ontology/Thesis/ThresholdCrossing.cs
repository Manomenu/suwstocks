using Suwstocks.Ontology.Knowledge;

namespace Suwstocks.Ontology.Thesis;

public sealed record ThresholdCrossing(
    long Observation,
    Indicator Indicator,
    string? Period,
    decimal Value,
    ValueKind Kind,
    NumericThreshold Threshold,
    SourceKind DocumentKind,
    string Document,
    DateOnly PublishedOn,
    DateTimeOffset RecordedAt
);
