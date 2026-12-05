namespace Suwstocks.Twins.Tests.Slack;

public sealed class RealSlackConformanceTests : SlackConformance
{
    internal override SlackTarget Target
    {
        get
        {
            if (RealSlackTarget.SkipReason(Environment.GetEnvironmentVariable) is { } reason)
            {
                Assert.Skip(reason);
            }
            return RealSlackTarget.From(Environment.GetEnvironmentVariable);
        }
    }
}
