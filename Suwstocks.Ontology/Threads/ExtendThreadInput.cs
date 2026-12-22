using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Threads;

public sealed record ExtendThreadInput(long Thread, long Event, string? Summary, string? Reason = null) : IActionInput;
