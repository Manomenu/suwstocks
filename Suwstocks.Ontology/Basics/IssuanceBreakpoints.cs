namespace Suwstocks.Ontology.Basics;

public sealed record IssuanceBreakpoints(DateOnly ComputedOn, int Companies, IReadOnlyList<decimal> Quantiles)
{
    public const int Top = 100;

    public const int TopDecile = 90;

    public bool IsComplete => Companies > 0 && Quantiles.Count == Top + 1;

    public int PositionOf(decimal growth) => Enumerable.Range(0, Top + 1).LastOrDefault(index => Quantiles[index] <= growth);
}
