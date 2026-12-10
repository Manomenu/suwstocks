namespace Suwstocks.Twins.AlphaVantage;

internal sealed record TwinEstimates(string Symbol, IReadOnlyList<TwinEstimate> Estimates);
