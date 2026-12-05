namespace Suwstocks.Server.Research;

internal sealed record PriceMove(DateOnly Day, double Change, double MarketChange, double Typical)
{
    public double Excess => Change - MarketChange;
}
