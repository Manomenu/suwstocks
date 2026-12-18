namespace Suwstocks.Server.Research;

internal sealed record ReadFilingArguments(
    string? AccessionNumber,
    int Offset = 0,
    string? Find = null,
    int? Length = null,
    string? Ticker = null
);
