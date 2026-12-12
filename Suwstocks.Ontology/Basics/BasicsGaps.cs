using System.Diagnostics;

namespace Suwstocks.Ontology.Basics;

public static class BasicsGaps
{
    public static bool IsInterruption(BasicsGap gap) =>
        gap switch
        {
            BasicsGap.FilingsUnavailable or BasicsGap.BreakpointsPending => true,
            BasicsGap.NoFigures or BasicsGap.ShortShareHistory => false,
            _ => throw new UnreachableException($"The gap {gap} is neither an interruption nor missing data: say which."),
        };
}
