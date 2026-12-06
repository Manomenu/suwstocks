namespace Suwstocks.Twins.Tests.Finnhub;

internal static class RealFinnhubTarget
{
    public const string KeyVariable = "FINNHUB_CONFORMANCE_KEY";

    public static string? SkipReason(Func<string, string?> environment) =>
        string.IsNullOrWhiteSpace(environment(KeyVariable))
            ? $"the real Finnhub run needs {KeyVariable}: the key of a free Finnhub account (docs/development.md)"
            : null;

    public static FinnhubTarget From(Func<string, string?> environment) =>
        new(new Uri("https://finnhub.io/api/v1/"), environment(KeyVariable) ?? "", "AAPL");
}
