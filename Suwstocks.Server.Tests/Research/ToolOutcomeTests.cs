using Suwstocks.Server.Research;

namespace Suwstocks.Server.Tests.Research;

public sealed class ToolOutcomeTests
{
    [Theory]
    [InlineData("Refused, nothing changed: send the arguments.")]
    [InlineData("Not finished: the questions 1 have no answer.")]
    public void A_refusal_without_its_reason_is_loud(string text) =>
        Assert.Throws<InvalidOperationException>(() => ToolOutcome.Answer(text));

    [Fact]
    public void A_refusal_with_its_reason_carries_it_for_the_work_log() =>
        Assert.Equal("query-missing", ToolOutcome.Refused(ResearchRefusal.QueryMissing, ResearchPrompt.NoQuery).Refusal);
}
