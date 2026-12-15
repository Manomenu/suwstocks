using Suwstocks.Server.Research;

namespace Suwstocks.Server.Tests.Research;

public sealed class ResearchPhasesTests
{
    private static readonly bool[] ClosingAfterEachTurn = [false, false, true, true, true, true];

    [Fact]
    public void A_research_works_until_what_is_left_of_its_budget_covers_only_closing_then_finishes_in_two_turns_and_closes()
    {
        var phases = ClosingAfterEachTurn.Aggregate(new List<ResearchPhase> { ResearchPhase.Working }, (seen, closing) =>
        {
            seen.Add(ResearchPhases.Next(seen[^1], closing));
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
