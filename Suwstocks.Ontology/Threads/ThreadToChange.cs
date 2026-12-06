namespace Suwstocks.Ontology.Threads;

public sealed record ThreadToChange(long Id, string Company, long? Assumption, string? ClosedAs);
