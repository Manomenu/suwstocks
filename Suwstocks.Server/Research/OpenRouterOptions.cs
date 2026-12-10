using System.ComponentModel.DataAnnotations;

namespace Suwstocks.Server.Research;

internal sealed class OpenRouterOptions
{
    [Required]
    [Url]
    public string BaseUrl { get; init; } = "";

    [Required]
    public string Model { get; init; } = "";

    public Dictionary<string, string> Names { get; init; } = [];

    public bool ModelKnown => Names.TryGetValue(Model, out var name) && name.Length > 0;

    public string Name => Names[Model];

    [Range(256, 32_768)]
    public int MaxReplyTokens { get; init; } = 4096;

    public string ApiKey { get; init; } = "";
}
