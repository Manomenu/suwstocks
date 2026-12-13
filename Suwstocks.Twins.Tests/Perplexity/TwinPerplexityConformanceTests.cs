namespace Suwstocks.Twins.Tests.Perplexity;

[Trait("criterion", "AC-service-twin-7")]
public sealed class TwinPerplexityConformanceTests(TwinPerplexityTarget twin) : PerplexityConformance, IClassFixture<TwinPerplexityTarget>
{
    internal override PerplexityTarget Target => twin.Target;
}
