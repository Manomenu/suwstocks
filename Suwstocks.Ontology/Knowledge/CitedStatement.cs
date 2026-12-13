namespace Suwstocks.Ontology.Knowledge;

public sealed record CitedStatement(long Id, string Words)
{
    private static readonly string[] Gaps = ["...", "…"];

    internal bool Says(string quote)
    {
        var said = Flat(Words);
        var from = 0;
        foreach (var part in quote.Split(Gaps, StringSplitOptions.RemoveEmptyEntries).Select(Flat).Where(part => part.Length > 0))
        {
            if (WholeWordsAt(said, part, from) is not { } at)
            {
                return false;
            }
            from = at + part.Length;
        }
        return from > 0;
    }

    private static int? WholeWordsAt(string said, string part, int from)
    {
        for (
            var at = said.IndexOf(part, from, StringComparison.OrdinalIgnoreCase);
            at >= 0;
            at = said.IndexOf(part, at + 1, StringComparison.OrdinalIgnoreCase)
        )
        {
            if (!WordGoesOn(said, at - 1, part[0]) && !WordGoesOn(said, at + part.Length, part[^1]))
            {
                return at;
            }
        }
        return null;
    }

    private static bool WordGoesOn(string said, int index, char edge) =>
        index >= 0 && index < said.Length && char.IsLetterOrDigit(said[index]) && char.IsLetterOrDigit(edge);

    private static string Flat(string text) =>
        string.Join(
            ' ',
            text.Replace('’', '\'')
                .Replace('‘', '\'')
                .Trim()
                .Trim('"', '“', '”')
                .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
        );
}
