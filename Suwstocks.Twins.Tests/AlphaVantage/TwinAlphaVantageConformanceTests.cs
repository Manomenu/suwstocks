namespace Suwstocks.Twins.Tests.AlphaVantage;

[Trait("criterion", "AC-service-twin-7")]
public sealed class TwinAlphaVantageConformanceTests(TwinAlphaVantageTarget twin)
    : AlphaVantageConformance,
        IClassFixture<TwinAlphaVantageTarget>
{
    internal override AlphaVantageTarget Target => twin.Target;
}
