namespace Suwstocks.Ontology.Knowledge;

public sealed record ObservationValue(string? Text = null, decimal? Number = null, bool? Flag = null, InitiativeStage? Stage = null);
