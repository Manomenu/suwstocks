namespace Suwstocks.Ontology.Knowledge;

public sealed record Statement(string Company, string Quarter, int Number, string Speaker, string Role, string Words)
{
    private const string Fragment = "statement-";

    public Uri UrlIn(Uri transcript) => new($"{transcript?.AbsoluteUri}#{Fragment}{Number}");

    internal static int? NumberIn(Uri url)
    {
        var fragment = url.Fragment.TrimStart('#');
        return fragment.StartsWith(Fragment, StringComparison.Ordinal) && int.TryParse(fragment[Fragment.Length..], out var number)
            ? number
            : null;
    }
}
