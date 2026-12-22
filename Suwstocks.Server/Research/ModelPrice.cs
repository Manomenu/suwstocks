namespace Suwstocks.Server.Research;

internal sealed record ModelPrice(decimal Input, decimal CacheWrite, decimal CacheRead, decimal Output, decimal Search)
{
    public decimal Of(long input, long cacheWrite, long cacheRead, long output, long searches) =>
        (input * Input) + (cacheWrite * CacheWrite) + (cacheRead * CacheRead) + (output * Output) + (searches * Search);
}
