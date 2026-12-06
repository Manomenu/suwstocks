using System.Net;
using System.Text.Json;

namespace Suwstocks.Twins.Tests.Finnhub;

public abstract class FinnhubConformance
{
    internal abstract FinnhubTarget Target { get; }

    [Fact]
    public async Task The_news_of_a_ticker_are_items_with_a_headline_a_url_and_a_unix_time_within_the_range()
    {
        var reply = await FinnhubWire.NewsAsync(Target, Target.Ticker, Target.Token);

        Assert.Equal(HttpStatusCode.OK, reply.Status);
        var items = reply.Json.EnumerateArray().ToList();
        Assert.NotEmpty(items);
        Assert.All(items, item =>
        {
            Assert.False(string.IsNullOrWhiteSpace(item.GetProperty("headline").GetString()));
            Assert.True(Uri.IsWellFormedUriString(item.GetProperty("url").GetString(), UriKind.Absolute));
            Assert.Equal(JsonValueKind.Number, item.GetProperty("datetime").ValueKind);
            var day = DateOnly.FromDateTime(DateTimeOffset.FromUnixTimeSeconds(item.GetProperty("datetime").GetInt64()).UtcDateTime);
            Assert.InRange(day, FinnhubWire.From.AddDays(-1), FinnhubWire.To.AddDays(1));
        });
    }

    [Fact]
    public async Task A_request_without_a_key_is_refused_as_unauthorized()
    {
        var reply = await FinnhubWire.NewsAsync(Target, Target.Ticker, null);

        Assert.Equal(HttpStatusCode.Unauthorized, reply.Status);
    }
}
