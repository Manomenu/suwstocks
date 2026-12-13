using Suwstocks.Server.Basics;

namespace Suwstocks.Server.Tests.Basics;

public sealed class BasicsFiguresTests
{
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
}
