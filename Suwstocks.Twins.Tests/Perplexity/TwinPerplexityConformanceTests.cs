namespace Suwstocks.Twins.Tests.Perplexity;

public sealed class TwinPerplexityConformanceTests(TwinPerplexityTarget twin) : PerplexityConformance, IClassFixture<TwinPerplexityTarget>
{
    internal override PerplexityTarget Target => twin.Target;
}
