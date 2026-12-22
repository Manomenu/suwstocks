namespace Suwstocks.Twins.Tests.AlphaVantage;

public sealed class TwinAlphaVantageConformanceTests(TwinAlphaVantageTarget twin)
    : AlphaVantageConformance,
        IClassFixture<TwinAlphaVantageTarget>
{
    internal override AlphaVantageTarget Target => twin.Target;
}
