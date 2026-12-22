namespace Suwstocks.Ontology.Actions;

public sealed record JournalEntry(
    long Id,
    DateTimeOffset At,
    Actor Actor,
    ActionName Action,
    string Company,
    JournalSubject? Subject,
    string? Reason
);
