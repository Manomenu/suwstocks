using Suwstocks.Ontology.Knowledge;

namespace Suwstocks.Ontology.Thesis;

public sealed record AssumptionWatch(
    Indicator? Indicator = null,
    SlotSubject? Subject = null,
    string? Period = null,
    EventKind? Event = null
);
