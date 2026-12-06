namespace Suwstocks.Ontology.Companies;

public sealed record ListedName(string? Name, bool Readable)
{
    public static ListedName Unreadable { get; } = new(null, Readable: false);

    public static ListedName NotListed { get; } = new(null, Readable: true);

    public static ListedName Of(string name) => new(name, Readable: true);

    internal string? ShownFor(Ticker ticker) => Readable ? Name ?? ticker.Value : null;
}
