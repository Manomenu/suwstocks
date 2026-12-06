using System.Net;
using Microsoft.Extensions.Time.Testing;
using Suwstocks.Twins.Api;

namespace Suwstocks.Twins.Tests.Finnhub;

public sealed class FinnhubTwinTests
{
    [Fact]
    [Trait("criterion", "AC-service-twin-16")]
    public async Task More_than_sixty_requests_in_a_minute_are_refused_for_the_limit_as_Finnhub_does()
    {
        var clock = new FakeTimeProvider();
        await using var twin = RunningTwin.Start([], clock: clock);
        var target = new FinnhubTarget(twin.FinnhubBaseAddress, "twin-tests", "HLVD");

        List<HttpStatusCode> inOneMinute = [];
        for (var request = 0; request < 61; request++)
        {
            inOneMinute.Add((await FinnhubWire.NewsAsync(target, "HLVD", target.Token)).Status);
        }
        clock.Advance(TimeSpan.FromMinutes(1));
        var nextMinute = await FinnhubWire.NewsAsync(target, "HLVD", target.Token);

        Assert.All(inOneMinute[..60], status => Assert.Equal(HttpStatusCode.OK, status));
        Assert.Equal(HttpStatusCode.TooManyRequests, inOneMinute[60]);
        Assert.Equal(HttpStatusCode.OK, nextMinute.Status);
    }

    [Fact]
    [Trait("criterion", "AC-service-twin-16")]
    public async Task The_twin_serves_sample_news_of_the_last_days_and_none_for_another_ticker()
    {
        await using var twin = RunningTwin.Start([]);
        var target = new FinnhubTarget(twin.FinnhubBaseAddress, "twin-tests", "HLVD");

        var sample = await FinnhubWire.NewsAsync(target, "HLVD", target.Token);
        var other = await FinnhubWire.NewsAsync(target, "NOSUCHQX", target.Token);

        Assert.Equal(2, sample.Json.GetArrayLength());
        Assert.Equal(0, other.Json.GetArrayLength());
    }
}
