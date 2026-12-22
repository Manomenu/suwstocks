using Suwstocks.Ontology.Companies;
using Suwstocks.Ontology.Thesis;

namespace Suwstocks.Ontology.Threads;

public sealed record ReadingEntry(
    ReadingEntryKind Kind,
    long Id,
    string Company,
    string CompanyName,
    DateTimeOffset At,
    ReadingThread? Thread,
    ThesisProposal? Proposal,
    ResearchRun? Research
);
