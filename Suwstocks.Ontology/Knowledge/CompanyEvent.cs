namespace Suwstocks.Ontology.Knowledge;

public sealed record CompanyEvent(
    long Id,
    EventKind Kind,
    string Title,
    DateOnly OccurredOn,
    bool Confirmed,
    long? Cause,
    IReadOnlyList<Source> Sources,
    DateTimeOffset? MergedAt,
    InsiderTrade? Trade = null
);
