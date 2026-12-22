namespace Suwstocks.Ontology.Knowledge;

public sealed record ObservationValueInput(string? Text = null, decimal? Number = null, bool? Flag = null, InitiativeStage? Stage = null);
