using Suwstocks.Ontology.Companies;

namespace Suwstocks.Ontology.Knowledge;

public sealed record FoundFact(Company Company, string? Subject, Company? Competitor, Slot Slot);
