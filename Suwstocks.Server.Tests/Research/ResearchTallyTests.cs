using Suwstocks.Server.Research;

namespace Suwstocks.Server.Tests.Research;

public sealed class ResearchTallyTests
{
    private static ResearchTally After(decimal budget, params decimal[] steps)
    {
        var tally = new ResearchTally { Budget = budget };
        foreach (var step in steps)
        {
            tally.Step(step);
            tally.Spent += step;
        }
        return tally;
    }

    [Fact]
    public void A_research_closes_once_what_is_left_is_less_than_twice_its_two_latest_steps_on_average()
    {
        Assert.False(After(1m, 0.1m, 0.1m, 0.1m).Closing);
        Assert.True(After(1m, 0.1m, 0.1m, 0.1m, 0.3m).Closing);
    }

    [Fact]
    public void After_one_step_the_reserve_is_twice_that_step()
    {
        Assert.False(After(1m, 0.3m).Closing);
        Assert.True(After(1m, 0.4m).Closing);
    }

    [Fact]
    public void A_cheap_closing_step_does_not_open_the_research_again()
    {
        var tally = After(1m, 0.3m, 0.3m);
        Assert.True(tally.Closing);

        tally.Step(0.001m);
        tally.Spent += 0.001m;

        Assert.True(tally.Closing);
    }

    [Fact]
    public void Before_any_step_a_research_closes_only_on_a_spent_budget() => Assert.False(After(1m).Closing);
}
