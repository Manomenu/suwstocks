using Suwstocks.Ontology.Basics;
using Suwstocks.Server.Basics;

namespace Suwstocks.Server.Tests.Basics;

public sealed class BasicsStaleTests
{
    private static readonly DateOnly ComputedOn = new(2026, 12, 1);
    private static readonly DateTimeOffset Now = new(2026, 12, 13, 8, 0, 0, TimeSpan.Zero);

    private static BasicsState Checked(IReadOnlySet<BasicsRule> answered) =>
        new("ACME", Now.AddHours(-1), "0000000001-26-000001", ComputedOn, answered, Interrupted: false);

    [Fact]
    public void A_check_that_answers_every_rule_on_the_current_breakpoints_is_not_checked_again() =>
        Assert.False(BasicsWatcher.IsStale(Checked(Enum.GetValues<BasicsRule>().ToHashSet()), ComputedOn, Now));

    [Fact]
    public void A_check_made_before_a_rule_was_added_is_checked_again_so_the_new_rule_gets_an_answer() =>
        Assert.True(BasicsWatcher.IsStale(Checked(new HashSet<BasicsRule>()), ComputedOn, Now));

    [Fact]
    public void A_check_made_on_older_breakpoints_is_checked_again() =>
        Assert.True(BasicsWatcher.IsStale(Checked(Enum.GetValues<BasicsRule>().ToHashSet()), ComputedOn.AddDays(1), Now));
}
