namespace Suwstocks.Ontology.Thesis;

public sealed record CompanyThesis(
    ThesisStatus Status,
    bool Rethink,
    IReadOnlyList<Assumption> Assumptions,
    IReadOnlyList<ThesisProposal> Proposals
);
