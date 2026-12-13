namespace Suwstocks.Twins.Tests.Perplexity;

public sealed class RealPerplexitySkipTests
{
    [Fact]
    [Trait("criterion", "AC-service-twin-7")]
    public void Without_the_key_the_real_run_is_skipped_and_the_reason_names_the_variable()
    {
        var reason = RealPerplexityTarget.SkipReason(_ => null);

        Assert.NotNull(reason);
        Assert.Contains(RealPerplexityTarget.KeyVariable, reason, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("criterion", "AC-service-twin-7")]
    public void With_the_key_the_real_run_is_not_skipped_and_sends_it()
    {
        var variables = new Dictionary<string, string> { [RealPerplexityTarget.KeyVariable] = "a-key" };

        Assert.Null(RealPerplexityTarget.SkipReason(variables.GetValueOrDefault));
        Assert.Equal("a-key", RealPerplexityTarget.From(variables.GetValueOrDefault).Key);
    }
}
