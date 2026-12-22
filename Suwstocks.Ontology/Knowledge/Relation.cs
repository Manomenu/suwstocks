using Suwstocks.Ontology.Companies;

namespace Suwstocks.Ontology.Knowledge;

public sealed record Relation(Company RecordedBy, IReadOnlyList<Slot> Slots);
