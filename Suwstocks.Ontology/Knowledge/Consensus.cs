namespace Suwstocks.Ontology.Knowledge;

public sealed record Consensus(string Company, DateOnly ReadOn, Uri Url, IReadOnlyList<ConsensusPeriod> Periods);
