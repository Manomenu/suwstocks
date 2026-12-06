using Suwstocks.Ontology.Companies;

namespace Suwstocks.Ontology.Knowledge;

public sealed record CompanyKnowledge(
    IReadOnlyList<Fundamental> RevenueEngines,
    IReadOnlyList<Fundamental> Competitors,
    IReadOnlyList<Fundamental> Initiatives,
    IReadOnlyList<Slot> Capital,
    IReadOnlyList<Slot> Management,
    IReadOnlyList<Company> CompetitorOf
)
{
    internal IEnumerable<FoundFact> FactsOf(Company company) =>
        [
            .. RevenueEngines
                .Concat(Competitors)
                .Concat(Initiatives)
                .SelectMany(fundamental =>
                    fundamental.Slots.Select(slot => new FoundFact(company, fundamental.Name, fundamental.Competitor, slot))
                ),
            .. Capital.Concat(Management).Select(slot => new FoundFact(company, Subject: null, Competitor: null, slot)),
        ];
}
