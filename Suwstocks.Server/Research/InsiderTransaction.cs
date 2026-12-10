namespace Suwstocks.Server.Research;

internal sealed record InsiderTransaction(string Code, DateOnly TradedOn, decimal Shares, decimal? Price);
