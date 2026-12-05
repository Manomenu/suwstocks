using System.ComponentModel.DataAnnotations;

namespace Suwstocks.Server.Research;

internal sealed class SecOptions
{
    [Required]
    [Url]
    public string BaseUrl { get; init; } = "";

    [Required]
    [Url]
    public string DataUrl { get; init; } = "";

    public string UserAgent { get; init; } = "";
}
