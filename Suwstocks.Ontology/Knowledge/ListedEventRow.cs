namespace Suwstocks.Ontology.Knowledge;

public sealed record ListedEventRow(
    long Id,
    string Company,
    string Kind,
    string Title,
    DateOnly OccurredOn,
    long? Cause,
    DateTime? MergedAt
);
