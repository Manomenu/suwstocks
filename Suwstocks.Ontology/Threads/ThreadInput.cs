using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Threads;

public sealed record ThreadInput(long Thread, string? Reason = null) : IActionInput;
