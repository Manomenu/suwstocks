namespace Suwstocks.Ontology.Companies;

public sealed record FollowedResearch(string Ticker, string Name, DateTimeOffset? CheckedAt, DateTimeOffset? StartedAt);
