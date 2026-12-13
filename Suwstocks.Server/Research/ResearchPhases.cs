namespace Suwstocks.Server.Research;

internal static class ResearchPhases
{
    public static ResearchPhase Next(ResearchPhase phase, bool exhausted, bool halfSpent) =>
        phase switch
        {
            ResearchPhase.Working when exhausted => ResearchPhase.Finishing,
            ResearchPhase.Working when halfSpent => ResearchPhase.HalfSpent,
            ResearchPhase.Working => ResearchPhase.Working,
            ResearchPhase.HalfSpent when exhausted => ResearchPhase.Finishing,
            ResearchPhase.HalfSpent => ResearchPhase.HalfSpent,
            ResearchPhase.Finishing => ResearchPhase.LastTurn,
            ResearchPhase.LastTurn => ResearchPhase.Closed,
            ResearchPhase.Closed => ResearchPhase.Closed,
            _ => throw new ArgumentOutOfRangeException(nameof(phase), phase, null),
        };

    public static bool OnlyFinishing(ResearchPhase phase) => phase is ResearchPhase.Finishing or ResearchPhase.LastTurn;
}
