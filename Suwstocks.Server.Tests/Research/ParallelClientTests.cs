using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Suwstocks.Server.Research;
using Suwstocks.Twins.Parallel;

namespace Suwstocks.Server.Tests.Research;

public sealed class ParallelClientTests(TestDatabase database, ClassServer server) : IClassFixture<ClassServer>
{
    private TestApp App => server.App;

    private static Task<ServiceReply<WebSearchFound, SearchFailure>> SearchAsync(
        WebApplicationFactory<Program> app,
        string query,
        DateOnly? asOf = null
    ) => app.Services.GetRequiredService<ParallelClient>().SearchAsync(query, asOf, TestContext.Current.CancellationToken);

    private static SearchFailure? FailureOf(ServiceReply<WebSearchFound, SearchFailure> reply) =>
        reply.Match(_ => (SearchFailure?)null, failure => failure);

    private static WebApplicationFactory<Program> With(WebApplicationFactory<Program> app, Dictionary<string, string?> settings) =>
        app.WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(settings))
        );

    [Fact]
    public async Task A_query_is_one_fast_search_of_at_most_five_results_and_its_pages_come_back_with_the_price_of_one_search()
    {
        database.SkipWhenUnavailable();

        var found = (await SearchAsync(App, "halvard calibration customers")).Match(
            answer => answer,
            failure => throw new InvalidOperationException($"expected pages, got {failure}")
        );
        var sent = App.Twin.Parallel.Received[^1];

        Assert.Equal(
            ["halvard calibration customers"],
            sent.GetProperty("search_queries").EnumerateArray().Select(query => query.GetString())
        );
        Assert.Equal(
            ("fast", ParallelClient.CharactersPerSearch, ParallelClient.ResultsPerSearch, false),
            (
                sent.GetProperty("mode").GetString(),
                sent.GetProperty("max_chars_total").GetInt32(),
                sent.GetProperty("advanced_settings").GetProperty("max_results").GetInt32(),
                sent.TryGetProperty("max_results", out _)
            )
        );
        Assert.Equal(ParallelClient.ResultsPerSearch, found.Pages.Count);
        Assert.Equal(ParallelClient.FastSearchPrice, found.Cost);
        Assert.All(found.Pages, page => Assert.Contains("halvard calibration customers", page.Content, StringComparison.Ordinal));
        Assert.Equal(("search.example", "2026-11-20"), (new Uri(found.Pages[0].Url).Host, found.Pages[0].PublishedOn));
    }

    [Fact]
    public async Task Without_a_key_nothing_is_sent_and_a_wrong_key_missing_credits_or_no_answer_are_failures_from_the_closed_set()
    {
        database.SkipWhenUnavailable();
        await using var noKey = With(App, new() { ["Parallel:ApiKey"] = " " });
        await using var wrongKey = With(App, new() { ["Parallel:ApiKey"] = "not-the-key" });
        await using var nobody = With(App, new() { ["Parallel:BaseUrl"] = "http://127.0.0.1:9/" });
        var asked = App.Twin.Parallel.Received.Count;

        var withoutKey = await SearchAsync(noKey, "halvard");
        var askedAfterNoKey = App.Twin.Parallel.Received.Count;
        var withWrongKey = await SearchAsync(wrongKey, "halvard");
        var outOfCredits = await SearchAsync(App, $"halvard {ParallelEndpoints.OutOfCredits}");
        var unanswered = await SearchAsync(nobody, "halvard");

        Assert.Equal(asked, askedAfterNoKey);
        Assert.Equal(
            [SearchFailure.NotConfigured, SearchFailure.NotConfigured, SearchFailure.OutOfCredits, SearchFailure.Unavailable],
            [FailureOf(withoutKey), FailureOf(withWrongKey), FailureOf(outOfCredits), FailureOf(unanswered)]
        );
    }

    [Fact]
    public async Task A_search_as_of_a_past_day_is_not_sent_because_parallel_searches_only_today_s_web()
    {
        database.SkipWhenUnavailable();
        var asked = App.Twin.Parallel.Received.Count;

        var reply = await SearchAsync(App, "halvard", new DateOnly(2026, 6, 1));

        Assert.Equal((SearchFailure?)SearchFailure.Unavailable, FailureOf(reply));
        Assert.Equal(asked, App.Twin.Parallel.Received.Count);
    }
}
