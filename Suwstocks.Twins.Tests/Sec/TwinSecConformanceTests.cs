namespace Suwstocks.Twins.Tests.Sec;

public sealed class TwinSecConformanceTests(TwinSecTarget twin) : SecConformance, IClassFixture<TwinSecTarget>
{
    internal override SecTarget Target => twin.Target;
}
