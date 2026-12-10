namespace Suwstocks.Ontology.Basics;

public sealed class BreakpointsRow(DateOnly computedOn, int companies, decimal[] quantiles)
{
    internal IssuanceBreakpoints ToBreakpoints() => new(computedOn, companies, quantiles);
}
