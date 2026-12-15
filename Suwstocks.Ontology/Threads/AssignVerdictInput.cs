using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Threads;

public sealed record AssignVerdictInput(long Event, VerdictKind? Verdict, long? Assumption = null, string? Reason = null) : IActionInput;
