namespace Suwstocks.Ontology.Knowledge;

public sealed record CitedStatement(long Id, string Words)
{
    private static readonly string[] Gaps = ["...", "\u2026"];

    internal bool Says(string quote)
    {
        var said = Flat(Words);
        var from = 0;
        foreach (var part in quote.Split(Gaps, StringSplitOptions.RemoveEmptyEntries).Select(Flat).Where(part => part.Length > 0))
        {
            var at = said.IndexOf(part, from, StringComparison.OrdinalIgnoreCase);
            if (at < 0)
            {
                return false;
            }
            from = at + part.Length;
        }
        return from > 0;
    }

    private static string Flat(string text) =>
        string.Join(' ', text.Trim().Trim('"', '\u201c', '\u201d').Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
