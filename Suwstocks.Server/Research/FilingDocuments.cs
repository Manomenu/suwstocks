using System.Net;
using System.Text.RegularExpressions;

namespace Suwstocks.Server.Research;

internal static partial class FilingDocuments
{
    [GeneratedRegex(
        @"<DOCUMENT>\s*<TYPE>(?<type>[^\r\n<]+)\s*(?:<SEQUENCE>[^\r\n<]*\s*)?<FILENAME>(?<file>[^\r\n<]+)\s*(?:<DESCRIPTION>(?<description>[^\r\n<]+))?"
    )]
    private static partial Regex Document();

    public static IReadOnlyList<FilingDocument> Of(string headers, Uri folder) =>
        [
            .. Document()
                .Matches(WebUtility.HtmlDecode(headers))
                .Select(found => new FilingDocument(
                    found.Groups["type"].Value.Trim(),
                    found.Groups["file"].Value.Trim(),
                    found.Groups["description"].Success ? found.Groups["description"].Value.Trim() : null,
                    new Uri(folder, found.Groups["file"].Value.Trim())
                )),
        ];
}
