namespace Suwstocks.Twins.Sec;

internal sealed record TwinInsiderTransaction(DateOnly Date, string Code, decimal Shares, decimal? Price);
