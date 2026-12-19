using System.Globalization;
using Suwstocks.Ontology.Knowledge;

namespace Suwstocks.Server.Research;

internal static class ConsensusPeriods
{
    private const string Year = "fiscal year";
    private const string Quarter = "fiscal quarter";

    public static IReadOnlyList<ConsensusPeriod> Of(IReadOnlyList<AlphaVantageEstimate> estimates)
    {
        var yearEnds = estimates.Where(estimate => estimate.Horizon == Year).Select(estimate => estimate.Date).OfType<DateOnly>().ToList();
        if (yearEnds is not [var anyEnd, ..])
        {
            return [];
        }
        return
        [
            .. estimates
                .Where(estimate => estimate.Date is not null && estimate.Horizon is Year or Quarter)
                .Select(estimate =>
                {
                    var ends = estimate.Date ?? default;
                    var year = estimate.Horizon == Year;
                    return new ConsensusPeriod(
                        year ? FiscalYearOf(ends, anyEnd).ToString(CultureInfo.InvariantCulture) : QuarterOf(ends, anyEnd),
                        ends,
                        year ? ConsensusHorizon.FiscalYear : ConsensusHorizon.FiscalQuarter,
                        estimate.RevenueAverage,
                        estimate.RevenueLow,
                        estimate.RevenueHigh,
                        Count(estimate.RevenueAnalysts),
                        estimate.EpsAverage,
                        estimate.EpsLow,
                        estimate.EpsHigh,
                        Count(estimate.EpsAnalysts),
                        estimate.EpsAverage7DaysAgo,
                        estimate.EpsAverage30DaysAgo,
                        estimate.EpsAverage60DaysAgo,
                        estimate.EpsAverage90DaysAgo,
                        Count(estimate.EpsUpLast7Days),
                        Count(estimate.EpsDownLast7Days),
                        Count(estimate.EpsUpLast30Days),
                        Count(estimate.EpsDownLast30Days)
                    );
                }),
        ];
    }

    private static int? Count(decimal? number) => number is { } value ? (int)decimal.Round(value) : null;

    private static int MonthsAfter(DateOnly day, DateOnly yearEnd) => ((day.Year - yearEnd.Year) * 12) + day.Month - yearEnd.Month;

    private static int FiscalYearOf(DateOnly day, DateOnly anyYearEnd)
    {
        var months = MonthsAfter(day, anyYearEnd);
        var yearsAfter = (int)Math.Ceiling(months / 12m);
        return anyYearEnd.Year + yearsAfter;
    }

    private static string QuarterOf(DateOnly ends, DateOnly anyYearEnd)
    {
        var months = MonthsAfter(ends, anyYearEnd);
        var intoYear = ((months % 12) + 12) % 12;
        var quarter = intoYear == 0 ? 4 : Math.Clamp((int)Math.Round(intoYear / 3m, MidpointRounding.AwayFromZero), 1, 4);
        return $"{FiscalYearOf(ends, anyYearEnd).ToString(CultureInfo.InvariantCulture)}-Q{quarter.ToString(CultureInfo.InvariantCulture)}";
    }
}
