using System.ComponentModel.DataAnnotations;

namespace Suwstocks.Server.Research;

internal sealed class OpenRouterOptions
{
    [Required]
    [Url]
    public string BaseUrl { get; init; } = "";

    [Required]
    public string Model { get; init; } = "";

    public string ApiKey { get; init; } = "";

    public ModelPriceCap? MaxPrice { get; init; }
}
