using System.ComponentModel.DataAnnotations;

namespace Suwstocks.Server.Research;

internal sealed class AnthropicOptions
{
    [Required]
    [Url]
    public string BaseUrl { get; init; } = "";

    [Required]
    public string Model { get; init; } = "";

    public string ApiKey { get; init; } = "";

    [Required]
    [Url]
    public string PricesUrl { get; init; } = "";

    public Dictionary<string, ClaudeModel> Models { get; init; } = [];

    public bool ModelKnown => Models.TryGetValue(Model, out var known) && known is { Name.Length: > 0, PricedAs.Length: > 0 };

    public ClaudeModel Chosen => Models[Model];

    [Range(1024, 64_000)]
    public int MaxReplyTokens { get; init; } = 16_000;

    [Range(0, 5)]
    public int MaxRetries { get; init; } = 2;
}
