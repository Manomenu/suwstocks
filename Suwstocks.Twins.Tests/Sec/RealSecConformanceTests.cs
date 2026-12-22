namespace Suwstocks.Twins.Tests.Sec;

public sealed class RealSecConformanceTests : SecConformance
{
    internal override SecTarget Target
    {
        get
        {
            if (RealSecTarget.SkipReason(Environment.GetEnvironmentVariable) is { } reason)
            {
                Assert.Skip(reason);
            }
            return RealSecTarget.From(Environment.GetEnvironmentVariable);
        }
    }
}
