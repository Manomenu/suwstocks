namespace Suwstocks.Twins.Tiingo;

internal sealed record TwinPrices(string Ticker, IReadOnlyList<TwinClose> Closes);
