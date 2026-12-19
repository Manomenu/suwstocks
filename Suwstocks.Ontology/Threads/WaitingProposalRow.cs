namespace Suwstocks.Ontology.Threads;

public sealed record WaitingProposalRow(
    long Id,
    string Company,
    string CompanyName,
    DateTime ProposedAt,
    string Edit,
    bool Unread,
    string? Reason
);
