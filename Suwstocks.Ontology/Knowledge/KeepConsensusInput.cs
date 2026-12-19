using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Knowledge;

public sealed record KeepConsensusInput(
    string Company,
    DateOnly ReadOn,
    Uri Url,
    IReadOnlyList<ConsensusPeriod> Periods,
    string? Reason = null
) : IActionInput;
