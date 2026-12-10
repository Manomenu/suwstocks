namespace Suwstocks.Twins.Tests.Parallel;

[Trait("criterion", "AC-service-twin-7")]
public sealed class TwinParallelConformanceTests(TwinParallelTarget twin) : ParallelConformance, IClassFixture<TwinParallelTarget>
{
    internal override ParallelTarget Target => twin.Target;
}
