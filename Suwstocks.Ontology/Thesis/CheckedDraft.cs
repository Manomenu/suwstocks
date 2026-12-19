namespace Suwstocks.Ontology.Thesis;

internal sealed record CheckedDraft(
    AssumptionKind Kind,
    string Claim,
    CheckedWatch Watch,
    string Threshold,
    string Horizon,
    NumericThreshold? NumericThreshold
)
{
    public AssumptionDraft Shown => new(Kind, Claim, Watch.Shown, Threshold, Horizon, NumericThreshold);
}
