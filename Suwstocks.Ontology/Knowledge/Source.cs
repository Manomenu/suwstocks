namespace Suwstocks.Ontology.Knowledge;

public sealed record Source(long Id, Uri Url, SourceKind Kind, string Title, DateOnly PublishedOn)
{
    internal bool Primary => Kind != SourceKind.Press;
}
