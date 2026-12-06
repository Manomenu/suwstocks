using Suwstocks.Ontology.Companies;

namespace Suwstocks.Ontology.Knowledge;

public sealed record NamedIn(Company Company, IReadOnlyList<Slot> Slots);
