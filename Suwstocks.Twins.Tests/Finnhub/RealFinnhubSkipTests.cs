namespace Suwstocks.Twins.Tests.Finnhub;

public sealed class RealFinnhubSkipTests
{
    [Fact]
    [Trait("criterion", "AC-service-twin-7")]
    public void Without_the_key_the_real_run_is_skipped_and_the_reason_names_the_variable()
    {
        var reason = RealFinnhubTarget.SkipReason(_ => null);

        Assert.NotNull(reason);
        Assert.Contains(RealFinnhubTarget.KeyVariable, reason, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("criterion", "AC-service-twin-7")]
    public void With_the_key_the_real_run_is_not_skipped_and_sends_it()
    {
        var variables = new Dictionary<string, string> { [RealFinnhubTarget.KeyVariable] = "a-key" };

        Assert.Null(RealFinnhubTarget.SkipReason(variables.GetValueOrDefault));
        Assert.Equal("a-key", RealFinnhubTarget.From(variables.GetValueOrDefault).Token);
    }
}
