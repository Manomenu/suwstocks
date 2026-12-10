namespace Suwstocks.Twins.Tests.French;

public sealed class TwinFrenchConformanceTests(TwinFrenchTarget twin) : FrenchConformance, IClassFixture<TwinFrenchTarget>
{
    internal override FrenchTarget Target => twin.Target;
}
