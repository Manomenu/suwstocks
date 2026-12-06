using Suwstocks.Ontology.Knowledge;

namespace Suwstocks.Ontology.Thesis;

internal sealed record CheckedWatch(Indicator? Indicator, string? Subject, string? Competitor, string? Period, EventKind? Event)
{
    public AssumptionWatch Shown =>
        new(Indicator, Subject is null && Competitor is null ? null : new SlotSubject(Subject ?? "", Competitor), Period, Event);
}
