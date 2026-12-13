namespace Suwstocks.Twins.Tests.AlphaVantage;

public sealed class RealAlphaVantageConformanceTests : AlphaVantageConformance
{
    internal override AlphaVantageTarget Target
    {
        get
        {
            if (RealAlphaVantageTarget.SkipReason(Environment.GetEnvironmentVariable) is { } reason)
            {
                Assert.Skip(reason);
            }
            return RealAlphaVantageTarget.From(Environment.GetEnvironmentVariable);
        }
    }
}
