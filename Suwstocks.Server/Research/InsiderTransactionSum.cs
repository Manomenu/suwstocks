using Suwstocks.Ontology.Knowledge;

namespace Suwstocks.Server.Research;

internal sealed record InsiderTransactionSum(TradeDirection Direction, DateOnly TradedOn, decimal Shares, decimal? Price)
{
    private const int PriceDecimals = 4;

    public static InsiderTransactionSum Of(TradeDirection direction, IReadOnlyList<InsiderTransaction> transactions)
    {
        var shares = transactions.Sum(transaction => transaction.Shares);
        var priced = transactions.Where(transaction => transaction.Price is not null).ToList();
        var pricedShares = priced.Sum(transaction => transaction.Shares);
        return new InsiderTransactionSum(
            direction,
            transactions.Min(transaction => transaction.TradedOn),
            shares,
            pricedShares > 0
                ? Math.Round(priced.Sum(transaction => transaction.Shares * (transaction.Price ?? 0)) / pricedShares, PriceDecimals)
                : null
        );
    }
}
