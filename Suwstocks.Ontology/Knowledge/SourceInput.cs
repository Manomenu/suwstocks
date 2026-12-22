namespace Suwstocks.Ontology.Knowledge;

public sealed record SourceInput(Uri Url, SourceKind Kind, string Title, DateOnly PublishedOn, Evidence? Evidence = null);
