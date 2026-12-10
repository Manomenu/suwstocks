namespace Suwstocks.Server.Research;

internal sealed record ParallelSearch(
    IReadOnlyList<string> SearchQueries,
    string Mode,
    int MaxCharsTotal,
    ParallelSettings AdvancedSettings
);
