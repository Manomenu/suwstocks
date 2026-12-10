namespace Suwstocks.Twins.Anthropic;

internal sealed class AnthropicSeed
{
    public string ApiKey { get; init; } = "";

    public List<string> Models { get; init; } = [];
}
