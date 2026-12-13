namespace Suwstocks.Server.Research;

internal static class ResearchPhases
{
    public static ResearchPhase Next(ResearchPhase phase, bool exhausted) =>
        phase switch
        {
            ResearchPhase.Working when exhausted => ResearchPhase.Finishing,
            ResearchPhase.Working => ResearchPhase.Working,
            ResearchPhase.Finishing => ResearchPhase.LastTurn,
            ResearchPhase.LastTurn => ResearchPhase.Closed,
            ResearchPhase.Closed => ResearchPhase.Closed,
            _ => throw new ArgumentOutOfRangeException(nameof(phase), phase, null),
        };

    public static bool OnlyFinishing(ResearchPhase phase) => phase is ResearchPhase.Finishing or ResearchPhase.LastTurn;
}
