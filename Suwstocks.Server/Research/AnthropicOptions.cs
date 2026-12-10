using System.ComponentModel.DataAnnotations;

namespace Suwstocks.Server.Research;

internal sealed class AnthropicOptions
{
    [Required]
    [Url]
    public string BaseUrl { get; init; } = "";

    [Required]
    public string Model { get; init; } = "";

    [Required]
    public string Name { get; init; } = "";

    public string ApiKey { get; init; } = "";

    [Required]
    [Url]
    public string PricesUrl { get; init; } = "";

    [Required]
    public string PricedAs { get; init; } = "";

    [Range(1024, 64_000)]
    public int MaxReplyTokens { get; init; } = 16_000;

    [Range(0, 5)]
    public int MaxRetries { get; init; } = 2;
}
