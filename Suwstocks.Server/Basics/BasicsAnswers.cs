using Suwstocks.Ontology.Basics;
using Suwstocks.Server.Research;

namespace Suwstocks.Server.Basics;

internal static class BasicsAnswers
{
    public static BasicsAnswerInput Microcap(decimal shares, DailyClose close, MicrocapLine line)
    {
        var value = Math.Round(shares * close.AdjClose, 0);
        return new BasicsAnswerInput(
            BasicsRule.NotMicrocap,
            value >= line.Dollars ? BasicsVerdict.Fits : BasicsVerdict.DoesNotFit,
            Measured: value,
            Compared: line.Dollars,
            From: Iso(close.Day),
            To: Iso(line.Month)
        );
    }

    public static BasicsAnswerInput Revenue(SecCompanyFacts facts) =>
        RevenueGrowth.Of(CompanyFigures.Revenue(facts)) is { } growth
            ? new BasicsAnswerInput(
                BasicsRule.RevenueGrowing,
                growth.Percent > 0 ? BasicsVerdict.Fits : BasicsVerdict.DoesNotFit,
                Measured: growth.Percent,
                Compared: 0,
                From: Iso(growth.From),
                To: Iso(growth.To)
            )
            : BasicsAnswerInput.Missing(BasicsRule.RevenueGrowing, BasicsGap.ShortRevenueHistory);

    public static BasicsAnswerInput Issuance(SecCompanyFacts facts, IssuanceBreakpoints? breakpoints)
    {
        if (ShareGrowth.Of(CompanyFigures.Diluted(facts)) is not { } growth)
        {
            return BasicsAnswerInput.Missing(BasicsRule.ShareIssuance, BasicsGap.ShortShareHistory);
        }
        if (breakpoints is null)
        {
            return BasicsAnswerInput.Missing(BasicsRule.ShareIssuance, BasicsGap.BreakpointsPending);
        }
        var line = breakpoints.Quantiles[IssuanceBreakpoints.TopDecile];
        return new BasicsAnswerInput(
            BasicsRule.ShareIssuance,
            growth.Percent > line ? BasicsVerdict.Flag : BasicsVerdict.NoFlag,
            Measured: growth.Percent,
            Compared: line,
            Position: breakpoints.PositionOf(growth.Percent),
            From: Iso(growth.From),
            To: Iso(growth.To)
        );
    }

    public static IReadOnlyList<ForecastInput> Read(IEnumerable<EarningsEstimate> estimates, DateOnly today, DateOnly earlier) =>
        [
            .. estimates.SelectMany(estimate =>
                estimate.AverageNinetyDaysAgo is { } before
                    ? new[]
                    {
                        new ForecastInput(estimate.FiscalYearEnd, today, estimate.Average),
                        new ForecastInput(estimate.FiscalYearEnd, earlier, before),
                    }
                    : [new ForecastInput(estimate.FiscalYearEnd, today, estimate.Average)]
            ),
        ];

    public static BasicsAnswerInput Forecasts(IEnumerable<EarningsEstimate> estimates, IReadOnlyList<ForecastInput> known, DateOnly today)
    {
        var years = estimates
            .Where(estimate => estimate.Analysts > 0 && estimate.FiscalYearEnd >= today)
            .OrderBy(estimate => estimate.FiscalYearEnd)
            .ToList();
        if (years.Count < 2)
        {
            return BasicsAnswerInput.Missing(BasicsRule.ForecastsRaised, BasicsGap.NoForecasts);
        }
        var (current, next) = (years[0], years[1]);
        var oldest = known
            .Where(forecast => forecast.FiscalYearEnd == next.FiscalYearEnd && forecast.KnownOn < today)
            .MinBy(forecast => forecast.KnownOn);
        if (oldest is null)
        {
            return BasicsAnswerInput.Missing(BasicsRule.ForecastsRaised, BasicsGap.NoEarlierForecast);
        }
        return new BasicsAnswerInput(
            BasicsRule.ForecastsRaised,
            next.Average > current.Average && next.Average > oldest.Eps ? BasicsVerdict.Fits : BasicsVerdict.DoesNotFit,
            Measured: next.Average,
            Compared: current.Average,
            Earlier: oldest.Eps,
            EarlierOn: oldest.KnownOn,
            From: Iso(current.FiscalYearEnd),
            To: Iso(next.FiscalYearEnd)
        );
    }

    private static string Iso(DateOnly day) => day.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
}
