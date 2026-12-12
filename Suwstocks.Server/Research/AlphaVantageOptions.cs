using System.ComponentModel.DataAnnotations;

namespace Suwstocks.Server.Research;

internal sealed class AlphaVantageOptions
{
    [Required]
    [Url]
    public string BaseUrl { get; init; } = "";

    public string ApiKey { get; init; } = "";
}
