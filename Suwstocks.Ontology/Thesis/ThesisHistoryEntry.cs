using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Thesis;

public sealed record ThesisHistoryEntry(JournalEntry Entry, ThesisEdit? Edit, StateChange? State, IReadOnlyList<long> Concerns);
