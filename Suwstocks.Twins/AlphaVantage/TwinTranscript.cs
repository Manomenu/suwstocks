namespace Suwstocks.Twins.AlphaVantage;

internal sealed record TwinTranscript(string Symbol, string Quarter, IReadOnlyList<TwinStatement> Statements);
