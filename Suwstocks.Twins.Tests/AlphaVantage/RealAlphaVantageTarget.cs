namespace Suwstocks.Twins.Tests.AlphaVantage;

internal static class RealAlphaVantageTarget
{
    public const string KeyVariable = "ALPHAVANTAGE_CONFORMANCE_KEY";

    public static string? SkipReason(Func<string, string?> environment) =>
        string.IsNullOrWhiteSpace(environment(KeyVariable))
            ? $"the real Alpha Vantage run needs {KeyVariable}: the key of a free Alpha Vantage account; it spends 4 of the 25 requests of the day (docs/development.md)"
            : null;

    public static AlphaVantageTarget From(Func<string, string?> environment) =>
        new(new Uri("https://www.alphavantage.co/"), environment(KeyVariable) ?? "", "IBM", "2024Q1");
}
