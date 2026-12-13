namespace Suwstocks.Ontology.Knowledge;

public sealed record PromiseTarget(
    Indicator Indicator,
    ValueKind Kind,
    string? Subject = null,
    string? Period = null,
    InitiativeStage? Stage = null,
    decimal? Low = null,
    decimal? High = null
);
