using System.Globalization;
using System.Net;
using System.Text.Json;

namespace Suwstocks.Twins.Tests.Tiingo;

public abstract class TiingoConformance
{
    internal abstract TiingoTarget Target { get; }

    [Fact]
    public async Task The_daily_prices_of_a_ticker_are_rows_of_a_day_and_its_adjusted_close_in_order_of_days_within_the_range()
    {
        var reply = await TiingoWire.PricesAsync(Target, Target.Ticker, Target.Token);

        Assert.Equal(HttpStatusCode.OK, reply.Status);
        var rows = reply.Json.EnumerateArray().ToList();
        Assert.NotEmpty(rows);
        var days = rows.Select(row =>
                DateOnly.FromDateTime(
                    DateTimeOffset.Parse(row.GetProperty("date").GetString() ?? "", CultureInfo.InvariantCulture).UtcDateTime
                )
            )
            .ToList();
        Assert.Equal(days.Order(), days);
        Assert.All(days, day => Assert.InRange(day, TiingoWire.From, TiingoWire.To));
        Assert.All(rows, row => Assert.Equal(JsonValueKind.Number, row.GetProperty("adjClose").ValueKind));
    }

    [Fact]
    public async Task An_unknown_ticker_is_404()
    {
        var reply = await TiingoWire.PricesAsync(Target, "NOSUCHTICKERQX", Target.Token);

        Assert.Equal(HttpStatusCode.NotFound, reply.Status);
    }

    [Fact]
    public async Task A_request_without_a_token_is_refused_as_unauthorized()
    {
        var reply = await TiingoWire.PricesAsync(Target, Target.Ticker, null);

        Assert.Contains(reply.Status, new[] { HttpStatusCode.Unauthorized, HttpStatusCode.Forbidden });
    }
}
