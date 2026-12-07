namespace Suwstocks.Ontology.Thesis;

internal sealed record PlannedEdit(
    bool First,
    AcceptedThesis After,
    string? Sentence,
    string? MarketBlind,
    IReadOnlyList<PlannedAssumption> Assumptions,
    IReadOnlyList<AssumptionRow> Current
)
{
    public ThesisEdit Shown =>
        new(
            Sentence,
            MarketBlind,
            [
                .. Assumptions.Select(one => new AssumptionEdit(
                    one.Change,
                    one.Target?.Id,
                    Replaced: null,
                    one.Draft?.Claim ?? one.Target?.Claim ?? "",
                    one.Draft?.Shown,
                    one.Facts,
                    one.Events
                )),
            ]
        );
}
