namespace Suwstocks.Server.Research;

internal sealed record ParallelResult(string? Url, string? Title, string? PublishDate, IReadOnlyList<string>? Excerpts);
