namespace Suwstocks.Twins.Tests.OpenRouter;

public sealed class RealOpenRouterSkipTests
{
    [Fact]
    [Trait("criterion", "AC-service-twin-7")]
    public void Without_the_key_the_real_run_is_skipped_and_the_reason_names_the_variable()
    {
        var reason = RealOpenRouterTarget.SkipReason(_ => null);

        Assert.NotNull(reason);
        Assert.Contains(RealOpenRouterTarget.KeyVariable, reason, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("criterion", "AC-service-twin-7")]
    public void With_the_key_the_real_run_is_not_skipped_and_the_model_can_be_chosen()
    {
        var variables = new Dictionary<string, string>
        {
            [RealOpenRouterTarget.KeyVariable] = "sk-or-v1-key",
            [RealOpenRouterTarget.ModelVariable] = "vendor/other-model",
        };

        Assert.Null(RealOpenRouterTarget.SkipReason(variables.GetValueOrDefault));
        Assert.Equal("vendor/other-model", RealOpenRouterTarget.From(variables.GetValueOrDefault).Model);
        Assert.Equal(
            RealOpenRouterTarget.DefaultModel,
            RealOpenRouterTarget.From(name => name == RealOpenRouterTarget.KeyVariable ? "k" : null).Model
        );
    }
}
