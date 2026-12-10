namespace Suwstocks.Ontology.Knowledge;

internal sealed record PromiseAddress(
    string? Company,
    long? Factor,
    Indicator Indicator,
    string? Subject,
    string? Period,
    InitiativeStage? Stage,
    decimal? Low,
    decimal? High
);
