using System.ComponentModel.DataAnnotations;

namespace Suwstocks.Server.Logos;

internal sealed class LogoOptions
{
    [Required]
    [Url]
    public string BaseUrl { get; init; } = "";
}
