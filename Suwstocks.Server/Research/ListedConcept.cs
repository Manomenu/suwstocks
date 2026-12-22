namespace Suwstocks.Server.Research;

internal sealed record ListedConcept(string Concept, string Unit, IReadOnlyList<SecFact> Facts);
