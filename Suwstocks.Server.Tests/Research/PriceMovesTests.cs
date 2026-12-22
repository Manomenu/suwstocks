using Suwstocks.Server.Research;

namespace Suwstocks.Server.Tests.Research;

public sealed class PriceMovesTests
{
    private const int Window = PriceMoves.Sessions;
    private const int Before = Window + 10;
    private static readonly DateOnly FirstDay = new(2026, 1, 1);

    private static List<DailyClose> Closes(IEnumerable<double> changes)
    {
        var close = 100m;
        List<DailyClose> closes = [new(FirstDay, close)];
        foreach (var (change, index) in changes.Select((change, index) => (change, index)))
        {
            close *= 1 + ((decimal)change / 100);
            closes.Add(new DailyClose(FirstDay.AddDays(index + 1), close));
        }
        return closes;
    }

    private static IEnumerable<double> Alternating(int count, double swing) =>
        Enumerable.Range(0, count).Select(index => index % 2 == 0 ? swing : -swing);

    private static List<DailyClose> Flat(int count) => Closes(Enumerable.Repeat(0.0, count));

    [Fact]
    public void A_drop_after_calm_sessions_is_unusual_and_the_same_drop_among_jumpy_sessions_is_not()
    {
        var calm = Closes([.. Alternating(Before, 0.3), -4]);
        var jumpy = Closes([.. Alternating(Before, 3), -4]);

        var move = Assert.Single(PriceMoves.Unusual(calm, Flat(Before + 1), FirstDay));
        Assert.Empty(PriceMoves.Unusual(jumpy, Flat(Before + 1), FirstDay));
        Assert.Equal((FirstDay.AddDays(Before + 1), -4.0), (move.Day, Math.Round(move.Change, 6)));
        Assert.InRange(move.Typical, 0.29, 0.31);
    }

    [Fact]
    public void A_jumpy_last_quarter_of_a_calm_year_does_not_hide_a_large_drop()
    {
        var company = Closes([.. Alternating(Before - 60, 0.3), .. Alternating(60, 3), -6]);

        var moves = PriceMoves.Unusual(company, Flat(Before + 1), FirstDay.AddDays(Before + 1));

        Assert.Equal(FirstDay.AddDays(Before + 1), Assert.Single(moves).Day);
    }

    [Fact]
    public void The_market_move_of_the_same_day_is_taken_away()
    {
        var company = Closes([.. Alternating(Before, 0.3), -4]);
        var market = Closes([.. Enumerable.Repeat(0.0, Before), -4]);

        Assert.Empty(PriceMoves.Unusual(company, market, FirstDay));
    }

    [Fact]
    public void A_company_that_moves_twice_as_much_as_the_market_is_judged_against_twice_the_market_move()
    {
        var market = Enumerable.Range(0, Before).Select(index => index % 2 == 0 ? 0.5 : -0.5).ToList();
        var own = Enumerable.Range(0, Before).Select(index => index % 4 < 2 ? 0.3 : -0.3).ToList();
        var company = Closes([.. market.Zip(own, (move, noise) => (2 * move) + noise), -10]);
        var marketCloses = Closes([.. market, -5]);
        var drop = Closes([.. market.Zip(own, (move, noise) => (2 * move) + noise), -5]);

        Assert.Empty(PriceMoves.Unusual(company, marketCloses, FirstDay));
        var move = Assert.Single(PriceMoves.Unusual(drop, Closes([.. market, 0]), FirstDay));
        Assert.InRange(move.Beta, 1.9, 2.1);
    }

    [Fact]
    public void A_company_listed_shorter_than_the_window_is_judged_against_all_its_sessions_from_the_fewest_on()
    {
        var young = Closes([.. Alternating(100, 0.3), -4]);
        var tooYoung = Closes([.. Alternating(PriceMoves.FewestSessions - 10, 0.3), -4]);

        Assert.Single(PriceMoves.Unusual(young, Flat(101), FirstDay));
        Assert.Empty(PriceMoves.Unusual(tooYoung, Flat(PriceMoves.FewestSessions - 9), FirstDay));
    }

    [Fact]
    public void A_day_before_the_first_day_looked_at_is_not_judged()
    {
        var enough = Closes([.. Alternating(Before, 0.3), -4]);

        Assert.Empty(PriceMoves.Unusual(enough, Flat(Before + 1), FirstDay.AddDays(Before + 2)));
    }

    [Fact]
    public void Only_days_both_series_have_count()
    {
        var company = Closes([.. Alternating(Before, 0.3), -4]);
        var market = Flat(Before + 1).Where(close => close.Day != FirstDay.AddDays(Before + 1)).ToList();

        Assert.Empty(PriceMoves.Unusual(company, market, FirstDay));
    }
}
