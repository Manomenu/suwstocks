namespace Suwstocks.Ontology.Thesis;

public sealed record CompanyThesis(
    string? Sentence,
    string? MarketBlind,
    string? NoThesis,
    bool Rethink,
    IReadOnlyList<Assumption> Assumptions,
    IReadOnlyList<ThesisProposal> Proposals
);
