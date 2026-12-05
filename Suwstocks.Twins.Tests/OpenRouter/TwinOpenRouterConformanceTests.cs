namespace Suwstocks.Twins.Tests.OpenRouter;

[Trait("criterion", "AC-service-twin-7")]
public sealed class TwinOpenRouterConformanceTests(TwinOpenRouterTarget twin) : OpenRouterConformance, IClassFixture<TwinOpenRouterTarget>
{
    internal override OpenRouterTarget Target => twin.Target;
}
