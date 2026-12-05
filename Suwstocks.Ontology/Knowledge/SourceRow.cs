using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Knowledge;

public sealed record SourceRow(long Backs, long Id, string Location, string Kind, string Title, DateOnly PublishedOn)
{
    internal const string Columns = "src.id, src.url AS Location, src.kind, src.title, src.published_on AS PublishedOn";

    internal Source ToSource() => new(Id, new Uri(Location), KebabCase.Parse<SourceKind>(Kind), Title, PublishedOn);
}
