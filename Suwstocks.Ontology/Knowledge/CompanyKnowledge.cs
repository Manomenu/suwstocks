using Suwstocks.Ontology.Companies;

namespace Suwstocks.Ontology.Knowledge;

public sealed record CompanyKnowledge(
    IReadOnlyList<Fundamental> RevenueEngines,
    IReadOnlyList<Fundamental> CostLines,
    IReadOnlyList<Slot> Result,
    IReadOnlyList<Fundamental> Competitors,
    IReadOnlyList<Fundamental> Initiatives,
    IReadOnlyList<Slot> Capital,
    IReadOnlyList<Slot> Management,
    IReadOnlyList<Company> CompetitorOf,
    IReadOnlyList<Fundamental> Factors,
    IReadOnlyList<Promise> Promises
)
{
    internal IEnumerable<FoundFact> FactsOf(Company company) =>
        [
            .. RevenueEngines
                .Concat(CostLines)
                .Concat(Competitors)
                .Concat(Initiatives)
                .Concat(Factors)
                .SelectMany(fundamental =>
                    fundamental.Slots.Select(slot => new FoundFact(company, fundamental.Name, fundamental.Competitor, slot))
                ),
            .. Result.Concat(Capital).Concat(Management).Select(slot => new FoundFact(company, Subject: null, Competitor: null, slot)),
        ];
}
