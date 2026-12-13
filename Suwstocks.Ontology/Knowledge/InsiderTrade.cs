namespace Suwstocks.Ontology.Knowledge;

public sealed record InsiderTrade(
    string Insider,
    InsiderRole Role,
    string? OfficerTitle,
    TradeDirection Direction,
    decimal Shares,
    decimal? Price
);
