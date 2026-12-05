namespace Suwstocks.Twins.Tests.Slack;

public sealed class RealSlackSkipTests
{
    [Fact]
    [Trait("criterion", "AC-service-twin-7")]
    public void Without_the_variables_the_real_run_is_skipped_and_the_reason_names_them()
    {
        var reason = RealSlackTarget.SkipReason(_ => null);

        Assert.NotNull(reason);
        Assert.Contains(RealSlackTarget.TokenVariable, reason, StringComparison.Ordinal);
        Assert.Contains(RealSlackTarget.ChannelVariable, reason, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("criterion", "AC-service-twin-7")]
    public void With_both_variables_the_real_run_is_not_skipped()
    {
        var variables = new Dictionary<string, string>
        {
            [RealSlackTarget.TokenVariable] = "token",
            [RealSlackTarget.ChannelVariable] = "C0REAL",
        };

        Assert.Null(RealSlackTarget.SkipReason(variables.GetValueOrDefault));
        Assert.Equal("C0REAL", RealSlackTarget.From(variables.GetValueOrDefault).Channel);
    }
}
