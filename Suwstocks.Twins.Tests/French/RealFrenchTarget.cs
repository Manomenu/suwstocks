namespace Suwstocks.Twins.Tests.French;

internal static class RealFrenchTarget
{
    public const string AddressVariable = "FRENCH_CONFORMANCE_URL";

    public static string? SkipReason(Func<string, string?> environment) =>
        string.IsNullOrWhiteSpace(environment(AddressVariable))
            ? $"the real run of Kenneth French's library needs {AddressVariable}: https://mba.tuck.dartmouth.edu/pages/faculty/ken.french/ftp/ (docs/development.md)"
            : null;

    public static FrenchTarget From(Func<string, string?> environment) => new(new Uri(environment(AddressVariable) ?? ""));
}
