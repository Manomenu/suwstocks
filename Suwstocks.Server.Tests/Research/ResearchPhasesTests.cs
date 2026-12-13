using Suwstocks.Server.Research;

namespace Suwstocks.Server.Tests.Research;

public sealed class ResearchPhasesTests
{
    private static readonly bool[] SpentAfterEachTurn = [false, false, true, true, true, true];

    [Fact]
    public void A_research_works_until_its_budget_is_spent_then_finishes_in_two_turns_and_closes()
    {
        var phases = SpentAfterEachTurn.Aggregate(new List<ResearchPhase> { ResearchPhase.Working }, (seen, exhausted) =>
        {
            seen.Add(ResearchPhases.Next(seen[^1], exhausted));
            return seen;
        });

        Assert.Equal(
            [
                ResearchPhase.Working,
                ResearchPhase.Working,
                ResearchPhase.Working,
                ResearchPhase.Finishing,
                ResearchPhase.LastTurn,
                ResearchPhase.Closed,
                ResearchPhase.Closed,
            ],
            phases
        );
    }

    [Fact]
    public void Only_the_two_finishing_phases_offer_only_recording_and_finish() =>
        Assert.Equal(
            [ResearchPhase.Finishing, ResearchPhase.LastTurn],
            Enum.GetValues<ResearchPhase>().Where(ResearchPhases.OnlyFinishing)
        );
}
