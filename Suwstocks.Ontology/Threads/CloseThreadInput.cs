using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Threads;

public sealed record CloseThreadInput(long Thread, ThreadClosure? As, string? Reason = null) : IActionInput;
