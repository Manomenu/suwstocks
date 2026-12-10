namespace Suwstocks.Twins.Tests.Anthropic;

[Trait("criterion", "AC-service-twin-7")]
public sealed class TwinAnthropicConformanceTests(TwinAnthropicTarget twin) : AnthropicConformance, IClassFixture<TwinAnthropicTarget>
{
    internal override AnthropicTarget Target => twin.Target;
}
