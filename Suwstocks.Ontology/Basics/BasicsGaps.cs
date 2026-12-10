using System.Diagnostics;

namespace Suwstocks.Ontology.Basics;

public static class BasicsGaps
{
    public static bool IsInterruption(BasicsGap gap) =>
        gap switch
        {
            BasicsGap.FilingsUnavailable
            or BasicsGap.PriceUnavailable
            or BasicsGap.LineUnavailable
            or BasicsGap.ForecastsUnavailable
            or BasicsGap.BreakpointsPending => true,
            BasicsGap.NoFigures
            or BasicsGap.ShortRevenueHistory
            or BasicsGap.NoShares
            or BasicsGap.NoForecasts
            or BasicsGap.NoEarlierForecast
            or BasicsGap.ShortShareHistory => false,
            _ => throw new UnreachableException($"The gap {gap} is neither an interruption nor missing data: say which."),
        };
}
