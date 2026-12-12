using Suwstocks.Server.Research;

namespace Suwstocks.Server.Tests.Research;

public sealed class ResearchPhasesTests
{
    [Fact]
    public void A_research_works_until_half_its_budget_then_finishes_in_two_turns_and_closes()
    {
        var phases = new (bool Exhausted, bool HalfSpent)[]
        {
            (false, false),
            (false, true),
            (false, true),
            (true, true),
            (true, true),
            (true, true),
            (true, true),
        }.Aggregate(new List<ResearchPhase> { ResearchPhase.Working }, (seen, spent) =>
        {
            seen.Add(ResearchPhases.Next(seen[^1], spent.Exhausted, spent.HalfSpent));
            return seen;
        });

        Assert.Equal(
            [
                ResearchPhase.Working,
                ResearchPhase.Working,
                ResearchPhase.HalfSpent,
                ResearchPhase.HalfSpent,
                ResearchPhase.Finishing,
                ResearchPhase.LastTurn,
                ResearchPhase.Closed,
                ResearchPhase.Closed,
            ],
            phases
        );
    }

    [Fact]
    public void A_research_that_spends_its_budget_at_once_skips_the_half_way_notice() =>
        Assert.Equal(ResearchPhase.Finishing, ResearchPhases.Next(ResearchPhase.Working, exhausted: true, halfSpent: true));

    [Fact]
    public void Only_the_two_finishing_phases_offer_only_recording_and_finish() =>
        Assert.Equal(
            [ResearchPhase.Finishing, ResearchPhase.LastTurn],
            Enum.GetValues<ResearchPhase>().Where(ResearchPhases.OnlyFinishing)
        );
}
