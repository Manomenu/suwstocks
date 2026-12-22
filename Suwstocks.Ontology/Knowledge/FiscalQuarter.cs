using System.Text.RegularExpressions;

namespace Suwstocks.Ontology.Knowledge;

public static partial class FiscalQuarter
{
    public static string? Parse(string? text) =>
        text?.Trim().ToUpperInvariant() is { } quarter && Pattern().IsMatch(quarter) ? quarter : null;

    [GeneratedRegex(@"^\d{4}Q[1-4]$")]
    private static partial Regex Pattern();
}
