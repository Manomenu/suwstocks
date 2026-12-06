using Suwstocks.Server.Research;

namespace Suwstocks.Server.Tests.Research;

public sealed class PriceMovesTests
{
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
        var calm = Closes([.. Alternating(70, 0.3), -4]);
        var jumpy = Closes([.. Alternating(70, 3), -4]);

        var move = Assert.Single(PriceMoves.Unusual(calm, Flat(71), FirstDay));
        Assert.Empty(PriceMoves.Unusual(jumpy, Flat(71), FirstDay));
        Assert.Equal((FirstDay.AddDays(71), -4.0), (move.Day, Math.Round(move.Change, 6)));
        Assert.InRange(move.Typical, 0.29, 0.31);
    }

    [Fact]
    public void The_market_move_of_the_same_day_is_taken_away()
    {
        var company = Closes([.. Alternating(70, 0.3), -4]);
        var market = Closes([.. Enumerable.Repeat(0.0, 70), -4]);

        Assert.Empty(PriceMoves.Unusual(company, market, FirstDay));
    }

    [Fact]
    public void A_company_that_moves_twice_as_much_as_the_market_is_judged_against_twice_the_market_move()
    {
        var market = Enumerable.Range(0, 70).Select(index => index % 2 == 0 ? 0.5 : -0.5).ToList();
        var own = Enumerable.Range(0, 70).Select(index => index % 4 < 2 ? 0.3 : -0.3).ToList();
        var company = Closes([.. market.Zip(own, (move, noise) => (2 * move) + noise), -10]);
        var marketCloses = Closes([.. market, -5]);
        var drop = Closes([.. market.Zip(own, (move, noise) => (2 * move) + noise), -5]);

        Assert.Empty(PriceMoves.Unusual(company, marketCloses, FirstDay));
        var move = Assert.Single(PriceMoves.Unusual(drop, Closes([.. market, 0]), FirstDay));
        Assert.InRange(move.Beta, 1.9, 2.1);
    }

    [Fact]
    public void A_day_without_sixty_sessions_before_it_or_before_the_first_day_looked_at_is_not_judged()
    {
        var few = Closes([.. Alternating(40, 0.3), -4]);
        var enough = Closes([.. Alternating(70, 0.3), -4]);

        Assert.Empty(PriceMoves.Unusual(few, Flat(41), FirstDay));
        Assert.Empty(PriceMoves.Unusual(enough, Flat(71), FirstDay.AddDays(72)));
    }

    [Fact]
    public void Only_days_both_series_have_count()
    {
        var company = Closes([.. Alternating(70, 0.3), -4]);
        var market = Flat(71).Where(close => close.Day != FirstDay.AddDays(71)).ToList();

        Assert.Empty(PriceMoves.Unusual(company, market, FirstDay));
    }
}
