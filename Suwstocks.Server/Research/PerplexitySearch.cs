namespace Suwstocks.Server.Research;

internal sealed record PerplexitySearch(string Query, string SearchType, int MaxResults, int MaxTokensPerPage, string? SnapshotAsOf);
