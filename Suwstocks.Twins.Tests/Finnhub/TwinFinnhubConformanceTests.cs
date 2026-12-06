namespace Suwstocks.Twins.Tests.Finnhub;

[Trait("criterion", "AC-service-twin-7")]
public sealed class TwinFinnhubConformanceTests(TwinFinnhubTarget twin) : FinnhubConformance, IClassFixture<TwinFinnhubTarget>
{
    internal override FinnhubTarget Target => twin.Target;
}
