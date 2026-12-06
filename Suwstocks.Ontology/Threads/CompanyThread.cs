namespace Suwstocks.Ontology.Threads;

public sealed record CompanyThread(
    long Id,
    long? Assumption,
    bool AssumptionRemoved,
    string Title,
    ThreadClosure? ClosedAs,
    DateTimeOffset OpenedAt,
    bool Unread,
    IReadOnlyList<ThreadEntry> Timeline
);
