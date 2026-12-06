namespace Suwstocks.Ontology.Companies;

public sealed record FollowedResearchRow(string Ticker, string Name, DateTime? CheckedAt, DateTime? StartedAt)
{
    internal FollowedResearch ToFollowed() =>
        new(
            Ticker,
            Name,
            CheckedAt is { } checkedAt ? new DateTimeOffset(checkedAt) : null,
            StartedAt is { } startedAt ? new DateTimeOffset(startedAt) : null
        );
}
