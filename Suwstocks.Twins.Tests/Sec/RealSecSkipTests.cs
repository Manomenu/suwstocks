namespace Suwstocks.Twins.Tests.Sec;

public sealed class RealSecSkipTests
{
    [Fact]
    [Trait("criterion", "AC-service-twin-7")]
    public void Without_the_user_agent_the_real_run_is_skipped_and_the_reason_names_the_variable()
    {
        var reason = RealSecTarget.SkipReason(_ => null);

        Assert.NotNull(reason);
        Assert.Contains(RealSecTarget.UserAgentVariable, reason, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("criterion", "AC-service-twin-7")]
    public void With_the_user_agent_the_real_run_is_not_skipped_and_sends_it()
    {
        var variables = new Dictionary<string, string> { [RealSecTarget.UserAgentVariable] = "Example Org admin@example.org" };

        Assert.Null(RealSecTarget.SkipReason(variables.GetValueOrDefault));
        Assert.Equal("Example Org admin@example.org", RealSecTarget.From(variables.GetValueOrDefault).UserAgent);
    }
}
