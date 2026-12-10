namespace Suwstocks.Server.Research;

internal sealed record ParallelAnswer(IReadOnlyList<ParallelResult>? Results, IReadOnlyList<ParallelUsage>? Usage);
