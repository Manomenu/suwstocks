using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Knowledge;

public sealed record MergeEventsInput(long Event, long Merged, string? Reason = null) : IActionInput;
