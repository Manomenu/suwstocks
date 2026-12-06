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
    bool EverEnded,
    int? BackDays,
    int OpenThreads,
    int ClosedThreads
)
{
    internal ResearchRun ToRun(IReadOnlyList<ResearchAnswer> questions)
    {
        var failure = Failure is null ? (ResearchFailure?)null : KebabCase.Parse<ResearchFailure>(Failure);
        return new(
            Id,
            Company,
            EndedAt is null ? ResearchState.Running
                : failure is null ? ResearchState.Finished
                : ResearchState.Failed,
            new DateTimeOffset(StartedAt),
            KebabCase.Parse<Actor>(StartedBy),
            EndedAt is { } ended ? new DateTimeOffset(ended) : null,
            failure,
            Facts,
            Events,
            Documents,
            News,
            Searches,
            questions,
            EverEnded,
            BackDays is { } days ? new LookedBack(days, OpenThreads, ClosedThreads) : null
        );
    }
}
