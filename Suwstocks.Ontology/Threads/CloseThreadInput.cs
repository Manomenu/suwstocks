using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Thesis;

namespace Suwstocks.Ontology.Threads;

public sealed record CloseThreadInput(long Thread, ThreadClosure? As, string? Reason = null) : IActionInput;
