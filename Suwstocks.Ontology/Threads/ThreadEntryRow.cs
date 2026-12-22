using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Knowledge;

namespace Suwstocks.Ontology.Threads;

public sealed record ThreadEntryRow(
    long Id,
    long Thread,
    long Event,
    string Title,
    string Kind,
    DateOnly OccurredOn,
    string? Verdict,
    string Summary,
    string By,
    DateTime At
)
{
    internal ThreadEntry ToEntry(IEnumerable<Source> sources) =>
        new(
            Id,
            Event,
            Title,
            KebabCase.Parse<EventKind>(Kind),
            OccurredOn,
            [.. sources],
            Verdict is null ? null : KebabCase.Parse<VerdictKind>(Verdict),
            Summary,
            KebabCase.Parse<Actor>(By),
            new DateTimeOffset(At)
        );
}
