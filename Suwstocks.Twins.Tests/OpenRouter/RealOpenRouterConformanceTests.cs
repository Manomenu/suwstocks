namespace Suwstocks.Twins.Tests.OpenRouter;

public sealed class RealOpenRouterConformanceTests : OpenRouterConformance
{
    internal override OpenRouterTarget Target
    {
        get
        {
            if (RealOpenRouterTarget.SkipReason(Environment.GetEnvironmentVariable) is { } reason)
            {
                Assert.Skip(reason);
            }
            return RealOpenRouterTarget.From(Environment.GetEnvironmentVariable);
        }
    }
}
