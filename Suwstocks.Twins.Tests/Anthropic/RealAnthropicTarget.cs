namespace Suwstocks.Twins.Tests.Anthropic;

internal static class RealAnthropicTarget
{
    public const string KeyVariable = "ANTHROPIC_CONFORMANCE_KEY";
    public const string Model = "claude-opus-5-5";

    public static string? SkipReason(Func<string, string?> environment) =>
        string.IsNullOrEmpty(environment(KeyVariable))
            ? $"the real Claude API run needs {KeyVariable} (a Claude API key; it spends a few tokens of the owner's credits, so it runs only with his consent) (docs/development.md)"
            : null;

    public static AnthropicTarget From(Func<string, string?> environment) =>
        new(new Uri("https://api.anthropic.com/"), environment(KeyVariable) ?? "", Model, _ => { });
}
