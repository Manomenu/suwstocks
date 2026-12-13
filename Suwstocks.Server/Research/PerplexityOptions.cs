using System.ComponentModel.DataAnnotations;

namespace Suwstocks.Server.Research;

internal sealed class PerplexityOptions
{
    [Required]
    [Url]
    public string BaseUrl { get; init; } = "";

    public string ApiKey { get; init; } = "";
}
