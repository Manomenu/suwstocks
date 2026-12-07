using System.Net;
using System.Net.Http.Json;
using Suwstocks.Ontology.Actions;
using Suwstocks.Server.Api;

namespace Suwstocks.Server.Tests.Research;

public sealed class DebugModeTests(TestDatabase database, ClassServer server) : IClassFixture<ClassServer>
{
    private const string OwnerInDebug = "owner-in-debug";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    [Trait("criterion", "AC-debug-mode-4")]
    public async Task Without_the_debug_mode_the_browser_cannot_start_a_research_and_says_the_mode_is_off()
    {
        database.SkipWhenUnavailable();
        using var client = server.App.CreateClient();
        var ticker = Calls.FreshTicker();
        await Calls.AddAsync(client, ticker);

        var mode = await client.GetFromJsonAsync<DebugMode>(DebugEndpoints.Route, Cancellation);
        var inDebug = await Calls.RunAsync(client, "research-company", new { ticker }, OwnerInDebug);

        Assert.False(mode?.Enabled);
        Assert.Equal(HttpStatusCode.BadRequest, inDebug.StatusCode);
    }

    [Fact]
    public async Task In_the_debug_mode_the_owner_starts_a_research_and_the_journal_says_he_did_it_in_debug()
    {
        database.SkipWhenUnavailable();
        await using var debug = server.App.WithWebHostBuilder(builder => builder.UseSetting("Debug:Enabled", "true"));
        using var client = debug.CreateClient();
        var ticker = Calls.FreshTicker();
        await Calls.AddAsync(client, ticker);

        var started = await Calls.RunAsync(client, "research-company", new { ticker }, OwnerInDebug);
        var entry = await started.Content.ReadFromJsonAsync<JournalEntry>(Cancellation);
        await Calls.ResearchEndedAsync(client, ticker);

        Assert.Equal(HttpStatusCode.OK, started.StatusCode);
        Assert.Equal(Actor.OwnerInDebug, entry?.Actor);
    }
}
