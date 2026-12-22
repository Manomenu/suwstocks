namespace Suwstocks.Twins.Tests.Finnhub;

public sealed class TwinFinnhubConformanceTests(TwinFinnhubTarget twin) : FinnhubConformance, IClassFixture<TwinFinnhubTarget>
{
    internal override FinnhubTarget Target => twin.Target;
}
