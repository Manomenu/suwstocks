namespace Suwstocks.Twins.Tests.Parallel;

public sealed class RealParallelConformanceTests : ParallelConformance
{
    internal override ParallelTarget Target
    {
        get
        {
            if (RealParallelTarget.SkipReason(Environment.GetEnvironmentVariable) is { } reason)
            {
                Assert.Skip(reason);
            }
            return RealParallelTarget.From(Environment.GetEnvironmentVariable);
        }
    }
}
