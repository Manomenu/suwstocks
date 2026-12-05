namespace Suwstocks.Twins.Tests.Sec;

[Trait("criterion", "AC-service-twin-7")]
public sealed class TwinSecConformanceTests(TwinSecTarget twin) : SecConformance, IClassFixture<TwinSecTarget>
{
    internal override SecTarget Target => twin.Target;
}
