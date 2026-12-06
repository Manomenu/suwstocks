using System.ComponentModel.DataAnnotations;

namespace Suwstocks.Server.Logos;

internal sealed class LogoOptions
{
    [Required]
    [Url]
    public string BaseUrl { get; init; } = "";

    [Range(1, 100_000)]
    public int Kept { get; init; } = 150;
}
