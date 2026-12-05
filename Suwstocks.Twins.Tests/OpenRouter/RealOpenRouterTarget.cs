namespace Suwstocks.Twins.Tests.OpenRouter;

internal static class RealOpenRouterTarget
{
    public const string KeyVariable = "OPENROUTER_CONFORMANCE_KEY";
    public const string ModelVariable = "OPENROUTER_CONFORMANCE_MODEL";
    public const string DefaultModel = "deepseek/deepseek-v4-flash";

    public static string? SkipReason(Func<string, string?> environment) =>
        string.IsNullOrEmpty(environment(KeyVariable))
            ? $"the real OpenRouter run needs {KeyVariable} (an OpenRouter API key; it spends a few tokens), and takes {ModelVariable} to test another model than {DefaultModel} (docs/development.md)"
            : null;

    public static OpenRouterTarget From(Func<string, string?> environment) =>
        new(
            new Uri("https://openrouter.ai/api/v1/"),
            environment(KeyVariable) ?? "",
            environment(ModelVariable) is { Length: > 0 } model ? model : DefaultModel,
            _ => { }
        );
}
