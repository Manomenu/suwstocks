using Suwstocks.Ontology.Companies;

namespace Suwstocks.Ontology.Knowledge;

public sealed record CompanyKnowledge(
    IReadOnlyList<Fundamental> RevenueEngines,
    IReadOnlyList<Fundamental> Competitors,
    IReadOnlyList<Fundamental> Initiatives,
    IReadOnlyList<Slot> Capital,
    IReadOnlyList<Slot> Management,
    IReadOnlyList<Company> CompetitorOf
);
