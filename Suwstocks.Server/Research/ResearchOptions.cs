using System.ComponentModel.DataAnnotations;

namespace Suwstocks.Server.Research;

internal sealed class ResearchOptions
{
    [Range(1, 200)]
    public int MaxTurns { get; init; } = 20;

    [Range(1000, 200_000)]
    public int MaxCharactersPerRead { get; init; } = 12_000;

    [Range(1, 365)]
    public int BackDays { get; init; } = 90;

    [Range(0, 20)]
    public int SearchesPerQuestion { get; init; } = 1;

    [Range(0, 50)]
    public int ScoutingSearches { get; init; } = 3;

    [Range(0, 10_000)]
    public int SearchesPerDay { get; init; } = 200;
}
