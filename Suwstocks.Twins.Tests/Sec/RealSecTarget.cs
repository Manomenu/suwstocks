namespace Suwstocks.Twins.Tests.Sec;

internal static class RealSecTarget
{
    public const string UserAgentVariable = "SEC_CONFORMANCE_USER_AGENT";

    public static string? SkipReason(Func<string, string?> environment) =>
        string.IsNullOrWhiteSpace(environment(UserAgentVariable))
            ? $"the real SEC run needs {UserAgentVariable}: the name and contact e-mail the SEC asks every caller to declare (docs/development.md)"
            : null;

    public static SecTarget From(Func<string, string?> environment) =>
        new(new Uri("https://www.sec.gov/"), new Uri("https://data.sec.gov/"), environment(UserAgentVariable) ?? "", "AAPL", 320193);
}
