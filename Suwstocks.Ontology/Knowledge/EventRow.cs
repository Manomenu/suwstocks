namespace Suwstocks.Ontology.Knowledge;

public sealed record EventRow(long Id, string Company, string Kind, string Title, DateOnly OccurredOn, long? MergedInto);
