namespace Suwstocks.Twins.Tests.Logos;

internal static class RealLogoTarget
{
    public const string AddressVariable = "LOGOS_CONFORMANCE_URL";

    public static string? SkipReason(Func<string, string?> environment) =>
        string.IsNullOrWhiteSpace(environment(AddressVariable))
            ? $"the real logo run needs {AddressVariable}: the logo service's address, https://logoapi.sh/ (docs/development.md)"
            : null;

    public static LogoTarget From(Func<string, string?> environment) => new(new Uri(environment(AddressVariable) ?? ""), "AAPL");
}
