namespace Suwstocks.Ontology.Knowledge;

public sealed record Source(
    long Id,
    Uri Url,
    SourceKind Kind,
    string Title,
    DateOnly PublishedOn,
    Statement? Statement = null,
    Evidence? Evidence = null,
    ConsensusCopy? Consensus = null
)
{
    internal static readonly SourceKind[] Secondary = [SourceKind.Press, SourceKind.Consensus, SourceKind.Other];

    internal bool Primary => !Secondary.Contains(Kind);
}
