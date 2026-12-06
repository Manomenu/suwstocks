using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Threads;

public sealed record OpenThreadInput(long Event, string? Title, string? Summary, long? Assumption = null, string? Reason = null)
    : IActionInput;
