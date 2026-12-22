namespace Suwstocks.Twins.Tests.Finnhub;

public sealed class RealFinnhubConformanceTests : FinnhubConformance
{
    internal override FinnhubTarget Target
    {
        get
        {
            if (RealFinnhubTarget.SkipReason(Environment.GetEnvironmentVariable) is { } reason)
            {
                Assert.Skip(reason);
            }
            return RealFinnhubTarget.From(Environment.GetEnvironmentVariable);
        }
    }
}
