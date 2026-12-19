namespace Suwstocks.Ontology.Thesis;

public sealed record NumericThreshold(ThresholdSide? Breaks, decimal? Number)
{
    internal bool CrossedBy(decimal value) =>
        Breaks switch
        {
            ThresholdSide.Below => value < Number,
            ThresholdSide.Above => value > Number,
            _ => false,
        };
}
