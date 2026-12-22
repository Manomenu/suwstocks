namespace Suwstocks.Ontology.Knowledge;

public sealed record Transcript(string Company, string Quarter, Uri Url, IReadOnlyList<Statement> Statements);
