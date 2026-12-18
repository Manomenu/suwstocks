using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Suwstocks.Server.Research;
using Suwstocks.Twins.Api;

namespace Suwstocks.Server.Tests.Research;

public sealed class AlphaVantageClientTests(TestDatabase database, ClassServer server) : IClassFixture<ClassServer>
{
    private TestApp App => server.App;

    private static AlphaVantageClient Client(WebApplicationFactory<Program> app) => app.Services.GetRequiredService<AlphaVantageClient>();

    private static AlphaVantageFailure? FailureOf<T>(ServiceReply<T, AlphaVantageFailure> reply) =>
        reply.Match(_ => (AlphaVantageFailure?)null, failure => failure);

    private static WebApplicationFactory<Program> With(WebApplicationFactory<Program> app, Dictionary<string, string?> settings) =>
        app.WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(settings))
        );

    [Fact]
    public async Task A_quarter_gives_its_statements_in_order_and_no_call_a_missing_key_or_the_daily_limit_are_failures_from_the_closed_set()
    {
        database.SkipWhenUnavailable();
        var cancel = TestContext.Current.CancellationToken;
        await using var noKey = With(App, new() { ["AlphaVantage:ApiKey"] = "" });
        await using var strict = RunningTwin.Start(["--AlphaVantage:RequestsPerDay=1"]);
        await using var limited = With(App, TestApp.PointedAt(strict));
        var asked = App.Twin.AlphaVantage.Asked.Count;

        var call = await Client(App).TranscriptAsync("HLVD", "2026Q3", cancel);
        var noCall = await Client(App).TranscriptAsync("HLVD", "2019Q1", cancel);
        var withoutKey = await Client(noKey).TranscriptAsync("HLVD", "2026Q3", cancel);
        var first = await Client(limited).TranscriptAsync("HLVD", "2026Q2", cancel);
        var overTheLimit = await Client(limited).TranscriptAsync("HLVD", "2026Q2", cancel);

        var statements = call.Match(found => found, failure => throw new InvalidOperationException($"expected statements, got {failure}"));
        Assert.Equal(5, statements.Count);
        Assert.Equal(("Ingrid Halvard", "CEO"), (statements[1].Speaker, statements[1].Role));
        Assert.Equal(AlphaVantageFailure.NotFound, FailureOf(noCall));
        Assert.Equal(AlphaVantageFailure.NotConfigured, FailureOf(withoutKey));
        Assert.Equal(asked + 2, App.Twin.AlphaVantage.Asked.Count);
        Assert.Null(FailureOf(first));
        Assert.Equal(AlphaVantageFailure.RateLimited, FailureOf(overTheLimit));
    }
}
