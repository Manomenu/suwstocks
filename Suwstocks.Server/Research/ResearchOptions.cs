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
}
