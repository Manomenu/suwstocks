namespace Suwstocks.Twins.Tests.Anthropic;

public sealed class RealAnthropicSkipTests
{
    [Fact]
    [Trait("criterion", "AC-service-twin-7")]
    public void Without_the_key_the_real_run_is_skipped_and_the_reason_names_the_variable()
    {
        var reason = RealAnthropicTarget.SkipReason(_ => null);

        Assert.NotNull(reason);
        Assert.Contains(RealAnthropicTarget.KeyVariable, reason, StringComparison.Ordinal);
        Assert.Null(RealAnthropicTarget.SkipReason(name => name == RealAnthropicTarget.KeyVariable ? "sk-ant-key" : null));
    }
}
