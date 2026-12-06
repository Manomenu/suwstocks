namespace Suwstocks.Twins.Tests.Tiingo;

internal static class RealTiingoTarget
{
    public const string KeyVariable = "TIINGO_CONFORMANCE_KEY";

    public static string? SkipReason(Func<string, string?> environment) =>
        string.IsNullOrWhiteSpace(environment(KeyVariable))
            ? $"the real Tiingo run needs {KeyVariable}: the key of a free Tiingo account (docs/development.md)"
            : null;

    public static TiingoTarget From(Func<string, string?> environment) =>
        new(new Uri("https://api.tiingo.com/"), environment(KeyVariable) ?? "", "AAPL");
}
