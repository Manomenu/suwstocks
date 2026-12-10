using System.ComponentModel.DataAnnotations;

namespace Suwstocks.Server.Research;

internal sealed class OpenRouterOptions
{
    [Required]
    [Url]
    public string BaseUrl { get; init; } = "";

    [Required]
    public string Model { get; init; } = "";

    [Required]
    public string Name { get; init; } = "";

    public string ApiKey { get; init; } = "";
}
