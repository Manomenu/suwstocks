namespace Suwstocks.Twins.Tests.Perplexity;

internal static class RealPerplexityTarget
{
    public const string KeyVariable = "PERPLEXITY_CONFORMANCE_KEY";

    public static string? SkipReason(Func<string, string?> environment) =>
        string.IsNullOrWhiteSpace(environment(KeyVariable))
            ? $"the real Perplexity run needs {KeyVariable}: the key of a Perplexity API account, each search costs $0.001 (docs/development.md)"
            : null;

    public static PerplexityTarget From(Func<string, string?> environment) =>
        new(new Uri("https://api.perplexity.ai/"), environment(KeyVariable) ?? "");
}
