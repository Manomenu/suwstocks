namespace Suwstocks.Twins.Tests.Parallel;

public sealed class TwinParallelConformanceTests(TwinParallelTarget twin) : ParallelConformance, IClassFixture<TwinParallelTarget>
{
    internal override ParallelTarget Target => twin.Target;
}
