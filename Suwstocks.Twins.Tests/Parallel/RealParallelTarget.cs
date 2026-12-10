namespace Suwstocks.Twins.Tests.Parallel;

internal static class RealParallelTarget
{
    public const string KeyVariable = "PARALLEL_CONFORMANCE_KEY";

    public static string? SkipReason(Func<string, string?> environment) =>
        string.IsNullOrWhiteSpace(environment(KeyVariable))
            ? $"the real Parallel run needs {KeyVariable}: the key of a Parallel account, each search costs $0.001 (docs/development.md)"
            : null;

    public static ParallelTarget From(Func<string, string?> environment) =>
        new(new Uri("https://api.parallel.ai/"), environment(KeyVariable) ?? "");
}
