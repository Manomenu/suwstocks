using Suwstocks.Ontology.Companies;

namespace Suwstocks.Ontology.Knowledge;

public sealed record Fundamental(string? Name, Company? Competitor, IReadOnlyList<Slot> Slots);
