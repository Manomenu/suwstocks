namespace Suwstocks.Twins.Tests.Perplexity;

public sealed class RealPerplexityConformanceTests : PerplexityConformance
{
    internal override PerplexityTarget Target
    {
        get
        {
            if (RealPerplexityTarget.SkipReason(Environment.GetEnvironmentVariable) is { } reason)
            {
                Assert.Skip(reason);
            }
            return RealPerplexityTarget.From(Environment.GetEnvironmentVariable);
        }
    }
}
