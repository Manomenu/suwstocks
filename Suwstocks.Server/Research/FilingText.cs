using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;

namespace Suwstocks.Server.Research;

internal static partial class FilingText
{
    [GeneratedRegex(@"<(script|style|ix:header)\b[^>]*>.*?</\1\s*>", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex Hidden();

    [GeneratedRegex("<[^>]*>", RegexOptions.Singleline)]
    private static partial Regex Tag();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Space();

    public static string Of(string html) =>
        Space().Replace(WebUtility.HtmlDecode(Tag().Replace(Hidden().Replace(html, " "), " ")), " ").Trim();

    public static string Slice(string text, int offset, int size, string again)
    {
        var start = Math.Clamp(offset, 0, text.Length);
        var end = Math.Min(text.Length, start + size);
        var more = end < text.Length ? string.Create(CultureInfo.InvariantCulture, $" For more, {again} with offset {end}.") : "";
        return string.Create(CultureInfo.InvariantCulture, $"Characters {start} to {end} of {text.Length}.{more}\n\n{text[start..end]}");
    }
}
