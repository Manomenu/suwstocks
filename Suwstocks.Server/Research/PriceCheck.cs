namespace Suwstocks.Server.Research;

internal sealed record PriceCheck(IReadOnlyList<PriceMove> Moves, PriceFailure? Failure)
{
    public static readonly PriceCheck None = new([], null);
}
