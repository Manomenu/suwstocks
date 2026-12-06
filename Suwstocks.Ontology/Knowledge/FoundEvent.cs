using Suwstocks.Ontology.Companies;

namespace Suwstocks.Ontology.Knowledge;

public sealed record FoundEvent(Company Company, CompanyEvent Event);
