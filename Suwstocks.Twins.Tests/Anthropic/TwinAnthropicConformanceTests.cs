namespace Suwstocks.Twins.Tests.Anthropic;

public sealed class TwinAnthropicConformanceTests(TwinAnthropicTarget twin) : AnthropicConformance, IClassFixture<TwinAnthropicTarget>
{
    internal override AnthropicTarget Target => twin.Target;
}
