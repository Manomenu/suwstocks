using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;

namespace Suwstocks.Server.Research;

internal static partial class FilingText
{
    private const int MostFound = 12;
    private const int Snippet = 160;

    [GeneratedRegex(@"<(script|style|ix:header)\b[^>]*>.*?</\1\s*>", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex Hidden();

    [GeneratedRegex("<[^>]*>", RegexOptions.Singleline)]
    private static partial Regex Tag();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Space();

    public static string Of(string html) =>
        Space()
            .Replace(WebUtility.HtmlDecode(Tag().Replace(Hidden().Replace(html, " "), " ")), " ")
            .Replace('\u2019', '\'')
            .Replace('\u2018', '\'')
            .Trim();

    public static string Slice(string text, int offset, int size, string again)
    {
        var start = Math.Clamp(offset, 0, text.Length);
        var end = Math.Min(text.Length, start + size);
        var more = end < text.Length ? string.Create(CultureInfo.InvariantCulture, $" For more, {again} with offset {end}.") : "";
        return string.Create(CultureInfo.InvariantCulture, $"Characters {start} to {end} of {text.Length}.{more}\n\n{text[start..end]}");
    }

    public static string Find(string text, string asked, string jump)
    {
        var words = asked.Replace('\u2019', '\'').Replace('\u2018', '\'');
        List<int> found = [];
        for (
            var at = text.IndexOf(words, StringComparison.OrdinalIgnoreCase);
            at >= 0 && found.Count < MostFound;
            at = text.IndexOf(words, at + words.Length, StringComparison.OrdinalIgnoreCase)
        )
        {
            found.Add(at);
        }
        if (found.Count == 0)
        {
            return string.Create(
                CultureInfo.InvariantCulture,
                $"\"{words}\" does not occur in the {text.Length} characters: try other words."
            );
        }
        return string.Join(
            '\n',
            [
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"\"{words}\" occurs here in the {text.Length} characters; to read one, {jump}:"
                ),
                .. found.Select(at =>
                    string.Create(CultureInfo.InvariantCulture, $"- offset {at}: {text[at..Math.Min(text.Length, at + Snippet)]}")
                ),
            ]
        );
    }
}
