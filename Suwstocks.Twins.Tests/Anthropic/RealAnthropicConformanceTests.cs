namespace Suwstocks.Twins.Tests.Anthropic;

public sealed class RealAnthropicConformanceTests : AnthropicConformance
{
    internal override AnthropicTarget Target
    {
        get
        {
            if (RealAnthropicTarget.SkipReason(Environment.GetEnvironmentVariable) is { } reason)
            {
                Assert.Skip(reason);
            }
            return RealAnthropicTarget.From(Environment.GetEnvironmentVariable);
        }
    }
}
