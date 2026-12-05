namespace Suwstocks.Twins.Tests.Slack;

[Trait("criterion", "AC-service-twin-7")]
public sealed class TwinSlackConformanceTests(TwinTarget twin) : SlackConformance, IClassFixture<TwinTarget>
{
    internal override SlackTarget Target => twin.Target;
}
