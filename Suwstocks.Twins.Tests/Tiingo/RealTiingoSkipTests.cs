namespace Suwstocks.Twins.Tests.Tiingo;

public sealed class RealTiingoSkipTests
{
    [Fact]
    [Trait("criterion", "AC-service-twin-7")]
    public void Without_the_key_the_real_run_is_skipped_and_the_reason_names_the_variable()
    {
        var reason = RealTiingoTarget.SkipReason(_ => null);

        Assert.NotNull(reason);
        Assert.Contains(RealTiingoTarget.KeyVariable, reason, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("criterion", "AC-service-twin-7")]
    public void With_the_key_the_real_run_is_not_skipped_and_sends_it()
    {
        var variables = new Dictionary<string, string> { [RealTiingoTarget.KeyVariable] = "a-key" };

        Assert.Null(RealTiingoTarget.SkipReason(variables.GetValueOrDefault));
        Assert.Equal("a-key", RealTiingoTarget.From(variables.GetValueOrDefault).Token);
    }
}
