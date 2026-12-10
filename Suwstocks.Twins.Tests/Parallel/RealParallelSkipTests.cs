namespace Suwstocks.Twins.Tests.Parallel;

public sealed class RealParallelSkipTests
{
    [Fact]
    [Trait("criterion", "AC-service-twin-7")]
    public void Without_the_key_the_real_run_is_skipped_and_the_reason_names_the_variable()
    {
        var reason = RealParallelTarget.SkipReason(_ => null);

        Assert.NotNull(reason);
        Assert.Contains(RealParallelTarget.KeyVariable, reason, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("criterion", "AC-service-twin-7")]
    public void With_the_key_the_real_run_is_not_skipped_and_sends_it()
    {
        var variables = new Dictionary<string, string> { [RealParallelTarget.KeyVariable] = "a-key" };

        Assert.Null(RealParallelTarget.SkipReason(variables.GetValueOrDefault));
        Assert.Equal("a-key", RealParallelTarget.From(variables.GetValueOrDefault).Key);
    }
}
