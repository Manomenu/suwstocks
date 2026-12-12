namespace Suwstocks.Ontology.Knowledge;

internal sealed record PromiseAddress(
    FactOwner Owner,
    Indicator Indicator,
    string? Subject,
    string? Period,
    InitiativeStage? Stage,
    decimal? Low,
    decimal? High
);
