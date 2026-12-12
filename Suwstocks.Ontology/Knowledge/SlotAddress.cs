namespace Suwstocks.Ontology.Knowledge;

internal sealed record SlotAddress(FactOwner Owner, Indicator Indicator, string? Subject, string? Competitor, string? Period);
