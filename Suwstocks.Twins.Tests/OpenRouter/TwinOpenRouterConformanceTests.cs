namespace Suwstocks.Twins.Tests.OpenRouter;

public sealed class TwinOpenRouterConformanceTests(TwinOpenRouterTarget twin) : OpenRouterConformance, IClassFixture<TwinOpenRouterTarget>
{
    internal override OpenRouterTarget Target => twin.Target;
}
