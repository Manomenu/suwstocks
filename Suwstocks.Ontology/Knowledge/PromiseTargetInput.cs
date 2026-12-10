namespace Suwstocks.Ontology.Knowledge;

public sealed record PromiseTargetInput(
    Indicator? Indicator,
    SlotSubject? Subject = null,
    string? Period = null,
    InitiativeStage? Stage = null,
    decimal? Low = null,
    decimal? High = null
);
