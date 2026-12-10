using Suwstocks.Ontology.Basics;
using Suwstocks.Server.Basics;

namespace Suwstocks.Server.Tests.Basics;

public sealed class BasicsFiguresTests
{
    private static readonly DateOnly Today = new(2026, 12, 10);

    private static AnnualFact Fact(int year, decimal value, int filedIn) =>
        new(new DateOnly(year, 12, 31), value, $"filing-{filedIn}", new DateOnly(filedIn, 2, 20));

    private static IEnumerable<AnnualFact> Filed(int fiscal, Func<int, decimal> value) =>
        Enumerable.Range(0, 3).Select(back => Fact(fiscal - back, value(fiscal - back), fiscal + 1));

    private static decimal Before(int year) => 100m + (year - 2020);

    private static decimal AfterSplit(int year) => Before(year) * 2;

    [Fact]
    public void Five_year_share_growth_chains_ratios_inside_each_annual_report_so_a_split_restated_later_is_no_issuance()
    {
        var facts = Filed(2021, Before).Concat(Filed(2023, AfterSplit)).Concat(Filed(2025, AfterSplit));

        var growth = ShareGrowth.Of(facts);

        Assert.Equal(new ShareGrowth(new DateOnly(2020, 12, 31), new DateOnly(2025, 12, 31), 5m), growth);
    }

    [Fact]
    public void Share_growth_is_unknown_when_the_reports_do_not_reach_five_years_back() =>
        Assert.Null(ShareGrowth.Of(Filed(2025, _ => 100m)));

    [Fact]
    public void Revenue_growth_is_the_average_yearly_growth_over_three_years_and_unknown_with_fewer()
    {
        List<AnnualFact> four = [Fact(2022, 100, 2023), Fact(2023, 110, 2024), Fact(2024, 120, 2025), Fact(2025, 133.1m, 2026)];

        Assert.Equal(10m, RevenueGrowth.Of(four)?.Percent);
        Assert.Null(RevenueGrowth.Of(four[1..]));
    }

    [Fact]
    public void The_microcap_line_is_the_twentieth_percentile_of_the_latest_month_in_dollars()
    {
        const string csv = """
            This file was created using the 202610 CRSP database.

            202609,  1172,      233.26,      431.70,      692.45,     1008.27,     1348.90
            202610,  1165,      235.92,      431.64,      706.23,     1011.61,     1349.50

            Copyright 2026 Eugene F. Fama and Kenneth R. French
            """;

        Assert.Equal(new MicrocapLine(new DateOnly(2026, 10, 1), 1_011_610_000m), FrenchClient.Parse(csv));
    }

    [Fact]
    public void Forecasts_fit_when_next_year_is_above_this_year_and_raised_since_the_oldest_known_value()
    {
        EarningsEstimate[] estimates =
        [
            new(new DateOnly(2026, 12, 31), 2.10m, 2.00m, 10),
            new(new DateOnly(2027, 12, 31), 2.55m, 2.40m, 10),
        ];
        var read = BasicsAnswers.Read(estimates, Today, Today.AddDays(-90));
        ForecastInput older = new(new DateOnly(2027, 12, 31), Today.AddDays(-200), 2.60m);

        var raised = BasicsAnswers.Forecasts(estimates, read, Today);
        var cut = BasicsAnswers.Forecasts(estimates, [.. read, older], Today);

        Assert.Equal((BasicsVerdict.Fits, 2.40m), (raised.Verdict, raised.Earlier));
        Assert.Equal((BasicsVerdict.DoesNotFit, 2.60m), (cut.Verdict, cut.Earlier));
    }

    [Fact]
    public void Forecasts_without_an_earlier_value_or_without_analysts_are_no_data()
    {
        EarningsEstimate[] estimates = [new(new DateOnly(2026, 12, 31), 2.10m, null, 10), new(new DateOnly(2027, 12, 31), 2.55m, null, 10)];

        Assert.Equal(
            BasicsGap.NoEarlierForecast,
            BasicsAnswers.Forecasts(estimates, BasicsAnswers.Read(estimates, Today, Today), Today).Gap
        );
        Assert.Equal(BasicsGap.NoForecasts, BasicsAnswers.Forecasts([estimates[0]], [], Today).Gap);
    }

    [Fact]
    public void A_missing_earlier_forecast_is_checked_again_after_a_day_because_the_reading_stored_today_answers_it()
    {
        Assert.True(BasicsGaps.IsInterruption(BasicsGap.NoEarlierForecast));
        Assert.False(BasicsGaps.IsInterruption(BasicsGap.NoForecasts));
    }

    [Fact]
    public void Breakpoints_give_each_growth_its_position_from_0_to_100_and_the_flag_starts_above_the_top_decile()
    {
        var breakpoints = IssuanceBreakpointsSource.Of([.. Enumerable.Range(0, 101).Select(value => (decimal)value)], Today);

        Assert.NotNull(breakpoints);
        Assert.Equal(90m, breakpoints.Quantiles[IssuanceBreakpoints.TopDecile]);
        Assert.Equal((0, 50, 100), (breakpoints.PositionOf(-5), breakpoints.PositionOf(50.5m), breakpoints.PositionOf(1000)));
        Assert.Null(IssuanceBreakpointsSource.Of([1m, 2m], Today));
    }
}
