using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Suwstocks.Server.Research;
using Suwstocks.Twins.Perplexity;

namespace Suwstocks.Server.Tests.Research;

public sealed class PerplexityClientTests(TestDatabase database, ClassServer server) : IClassFixture<ClassServer>
{
    private TestApp App => server.App;

    private static Task<ServiceReply<WebSearchFound, SearchFailure>> SearchAsync(
        WebApplicationFactory<Program> app,
        string query,
        DateOnly? asOf = null
    ) => app.Services.GetRequiredService<PerplexityClient>().SearchAsync(query, asOf, TestContext.Current.CancellationToken);

    private static SearchFailure? FailureOf(ServiceReply<WebSearchFound, SearchFailure> reply) =>
        reply.Match(_ => (SearchFailure?)null, failure => failure);

    private static WebSearchFound Found(ServiceReply<WebSearchFound, SearchFailure> reply) =>
        reply.Match(answer => answer, failure => throw new InvalidOperationException($"expected pages, got {failure}"));

    private static WebApplicationFactory<Program> With(WebApplicationFactory<Program> app, Dictionary<string, string?> settings) =>
        app.WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(settings))
        );

    [Fact]
    public async Task A_query_is_one_fast_search_of_at_most_five_results_from_today_s_web_with_the_price_of_one_search()
    {
        database.SkipWhenUnavailable();

        var found = Found(await SearchAsync(App, "halvard calibration customers"));
        var sent = App.Twin.Perplexity.Received[^1];

        Assert.Equal(
            ("halvard calibration customers", "fast", PerplexityClient.ResultsPerSearch, PerplexityClient.TokensPerPage, false),
            (
                sent.GetProperty("query").GetString(),
                sent.GetProperty("search_type").GetString(),
                sent.GetProperty("max_results").GetInt32(),
                sent.GetProperty("max_tokens_per_page").GetInt32(),
                sent.TryGetProperty("snapshot_as_of", out _)
            )
        );
        Assert.Equal(PerplexityClient.ResultsPerSearch, found.Pages.Count);
        Assert.Equal(PerplexityClient.FastSearchPrice, found.Cost);
        Assert.All(found.Pages, page => Assert.Contains("halvard calibration customers", page.Content, StringComparison.Ordinal));
        Assert.Equal(("search.example", "2026-11-20"), (new Uri(found.Pages[0].Url).Host, found.Pages[0].PublishedOn));
    }

    [Fact]
    public async Task A_search_as_of_a_day_asks_for_the_web_as_it_was_at_the_start_of_that_day()
    {
        database.SkipWhenUnavailable();

        await SearchAsync(App, "halvard as it was", new DateOnly(2026, 6, 1));

        Assert.Equal("2026-06-01T00:00:00Z", App.Twin.Perplexity.Received[^1].GetProperty("snapshot_as_of").GetString());
    }

    [Fact]
    public async Task Without_a_key_nothing_is_sent_and_a_wrong_key_missing_credits_or_no_answer_are_failures_from_the_closed_set()
    {
        database.SkipWhenUnavailable();
        await using var noKey = With(App, new() { ["Perplexity:ApiKey"] = " " });
        await using var wrongKey = With(App, new() { ["Perplexity:ApiKey"] = "not-the-key" });
        await using var nobody = With(App, new() { ["Perplexity:BaseUrl"] = "http://127.0.0.1:9/" });
        var asked = App.Twin.Perplexity.Received.Count;

        var withoutKey = await SearchAsync(noKey, "halvard");
        var askedAfterNoKey = App.Twin.Perplexity.Received.Count;
        var withWrongKey = await SearchAsync(wrongKey, "halvard");
        var outOfCredits = await SearchAsync(App, $"halvard {PerplexityEndpoints.OutOfCredits}");
        var unanswered = await SearchAsync(nobody, "halvard");

        Assert.Equal(asked, askedAfterNoKey);
        Assert.Equal(
            [SearchFailure.NotConfigured, SearchFailure.NotConfigured, SearchFailure.OutOfCredits, SearchFailure.Unavailable],
            [FailureOf(withoutKey), FailureOf(withWrongKey), FailureOf(outOfCredits), FailureOf(unanswered)]
        );
    }
}
