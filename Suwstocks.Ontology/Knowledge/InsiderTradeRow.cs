using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Knowledge;

public sealed record InsiderTradeRow(
    long Event,
    string Insider,
    string Role,
    string? OfficerTitle,
    string Direction,
    decimal Shares,
    decimal? Price
)
{
    public const string Columns =
        "t.event AS Event, t.insider AS Insider, t.role AS Role, t.officer_title AS OfficerTitle, t.direction AS Direction, t.shares AS Shares, t.price AS Price";

    public InsiderTrade ToTrade() =>
        new(Insider, KebabCase.Parse<InsiderRole>(Role), OfficerTitle, KebabCase.Parse<TradeDirection>(Direction), Shares, Price);
}
