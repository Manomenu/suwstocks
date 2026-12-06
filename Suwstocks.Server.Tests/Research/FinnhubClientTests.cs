using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Suwstocks.Server.Research;
using Suwstocks.Twins.Api;

namespace Suwstocks.Server.Tests.Research;

public sealed class FinnhubClientTests(TestDatabase database, ClassServer server) : IClassFixture<ClassServer>
{
    private TestApp App => server.App;

    private static readonly DateOnly First = new(2000, 1, 1);
    private static readonly DateOnly Last = new(2100, 1, 1);

    private static FinnhubClient Finnhub(WebApplicationFactory<Program> app) => app.Services.GetRequiredService<FinnhubClient>();

    private static NewsFailure? FailureOf<T>(ServiceReply<T, NewsFailure> reply) =>
        reply.Match(_ => (NewsFailure?)null, failure => failure);

    private static WebApplicationFactory<Program> With(WebApplicationFactory<Program> app, Dictionary<string, string?> settings) =>
        app.WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(settings))
        );

    [Fact]
    [Trait("criterion", "AC-service-twin-13")]
    public async Task A_ticker_leads_to_its_news_newest_first_with_headline_summary_publisher_address_and_time()
    {
        database.SkipWhenUnavailable();

        var news = (await Finnhub(App).CompanyNewsAsync("HLVD", First, Last, TestContext.Current.CancellationToken)).Match(
            answer => answer,
            failure => throw new InvalidOperationException($"expected news, got {failure}")
        );

        Assert.Equal(2, news.Count);
        Assert.Equal(news.OrderByDescending(item => item.PublishedAt), news);
        Assert.Equal("Halvard Instruments wins a calibration contract with a regional utility", news[0].Headline);
        Assert.Equal(
            (
                "Halvard Instruments said a regional utility chose its calibration software for five years.",
                "Twin Wire",
                "news.example",
                new TimeSpan(13, 30, 0)
            ),
            (news[0].Summary, news[0].Source, news[0].Url.Host, news[0].PublishedAt.UtcDateTime.TimeOfDay)
        );
        Assert.Equal(TimeSpan.FromDays(1), news[0].PublishedAt - news[1].PublishedAt);
    }

    [Fact]
    [Trait("criterion", "AC-service-twin-13")]
    public async Task Without_a_key_nothing_is_sent_and_a_refusal_for_the_limit_is_a_failure_from_the_closed_set()
    {
        database.SkipWhenUnavailable();
        var cancel = TestContext.Current.CancellationToken;
        await using var noKey = With(App, new() { ["Finnhub:ApiKey"] = "" });
        await using var strict = RunningTwin.Start(["--Finnhub:RequestsPerMinute=1"]);
        await using var limited = With(App, TestApp.PointedAt(strict));
        var asked = App.Twin.Finnhub.Asked.Count;

        var withoutKey = await Finnhub(noKey).CompanyNewsAsync("HLVD", First, Last, cancel);
        var first = await Finnhub(limited).CompanyNewsAsync("HLVD", First, Last, cancel);
        var overTheLimit = await Finnhub(limited).CompanyNewsAsync("HLVD", First, Last, cancel);

        Assert.Equal(NewsFailure.NotConfigured, FailureOf(withoutKey));
        Assert.Equal(asked, App.Twin.Finnhub.Asked.Count);
        Assert.Null(FailureOf(first));
        Assert.Equal(NewsFailure.RateLimited, FailureOf(overTheLimit));
    }

    [Fact]
    [Trait("criterion", "AC-service-twin-14")]
    public async Task At_most_fifty_requests_for_news_go_out_in_a_minute_even_when_more_are_sent_at_once()
    {
        database.SkipWhenUnavailable();
        var cancel = TestContext.Current.CancellationToken;
        await using var twin = RunningTwin.Start(["--Finnhub:RequestsPerMinute=0"]);
        var clock = new FakeTimeProvider();
        await using var paced = With(App, TestApp.PointedAt(twin))
            .WithWebHostBuilder(builder => builder.ConfigureTestServices(services => services.AddSingleton<TimeProvider>(clock)));
        var finnhub = Finnhub(paced);

        List<Task<ServiceReply<IReadOnlyList<NewsItem>, NewsFailure>>> waiting =
        [
            .. Enumerable.Range(0, NewsPace.PerMinute + 1).Select(_ => finnhub.CompanyNewsAsync("HLVD", First, Last, cancel)),
        ];
        while (waiting.Count > 1)
        {
            waiting.Remove(await Task.WhenAny(waiting).WaitAsync(cancel));
        }
        var withinTheMinute = twin.Finnhub.Asked.Count;
        clock.Advance(NewsPace.Window - TimeSpan.FromTicks(1));
        var justBeforeIt = twin.Finnhub.Asked.Count;
        var lastWaitedJustBeforeIt = !waiting[0].IsCompleted;
        clock.Advance(TimeSpan.FromTicks(1));
        await waiting[0].WaitAsync(cancel);

        Assert.Equal(NewsPace.PerMinute, withinTheMinute);
        Assert.Equal(NewsPace.PerMinute, justBeforeIt);
        Assert.True(lastWaitedJustBeforeIt);
        Assert.Equal(NewsPace.PerMinute + 1, twin.Finnhub.Asked.Count);
    }
}
