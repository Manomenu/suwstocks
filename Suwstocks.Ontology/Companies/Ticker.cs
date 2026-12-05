using System.Text.RegularExpressions;

namespace Suwstocks.Ontology.Companies;

public readonly partial record struct Ticker
{
    private Ticker(string value)
    {
        Value = value;
    }

    public string Value { get; }

    [GeneratedRegex("^[A-Z]{1,5}([.-][A-Z]{1,2})?$")]
    private static partial Regex UsListed();

    public static Ticker? Parse(string? text)
    {
        var value = text?.Trim().ToUpperInvariant() ?? "";
        return UsListed().IsMatch(value) ? new Ticker(value) : null;
    }
}
