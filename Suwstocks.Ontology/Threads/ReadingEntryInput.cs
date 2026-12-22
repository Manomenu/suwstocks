using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Threads;

public sealed record ReadingEntryInput(ReadingEntryKind? Kind, long Id, string? Reason = null) : IActionInput;
