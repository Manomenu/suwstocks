using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Companies;

public sealed record ResearchRunRow(
    long Id,
    string Company,
    DateTime StartedAt,
    string StartedBy,
    DateTime? EndedAt,
    string? Failure,
    int Facts,
    int Events,
    int Documents,
    int News,
    int Searches,
    bool SearchUnavailable,
    bool EverEnded,
    int? BackDays,
    int OpenThreads,
    int ClosedThreads
)
{
    private ResearchState State =>
        (EndedAt, Failure) switch
        {
            (null, _) => new ResearchRunning(),
            ({ } ended, null) => new ResearchFinished(
                new DateTimeOffset(ended),
                BackDays is { } days ? new LookedBack(days, OpenThreads, ClosedThreads) : null
            ),
            ({ } ended, { } failure) => new ResearchFailed(new DateTimeOffset(ended), KebabCase.Parse<ResearchFailure>(failure)),
        };

    internal ResearchRun ToRun(IReadOnlyList<ResearchAnswer> questions) =>
        new(
            Id,
            Company,
            State,
            new DateTimeOffset(StartedAt),
            KebabCase.Parse<Actor>(StartedBy),
            Facts,
            Events,
            Documents,
            News,
            Searches,
            SearchUnavailable,
            questions,
            EverEnded
        );
}
