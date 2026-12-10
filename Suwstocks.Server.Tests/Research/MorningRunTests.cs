using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Companies;
using Suwstocks.Ontology.Threads;
using Suwstocks.Server.Api;
using Suwstocks.Server.Research;
using Suwstocks.Twins.Tiingo;

namespace Suwstocks.Server.Tests.Research;

[Collection(typeof(ResearchRunsAlone))]
public sealed class MorningRunTests(TestDatabase database, ClassServer server) : IClassFixture<ClassServer>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static readonly DateTimeOffset AfterEveryRunOfTheDatabase = new(2100, 1, 4, 8, 0, 0, TimeSpan.Zero);

    private readonly FakeTimeProvider clock = new(AfterEveryRunOfTheDatabase) { AutoAdvanceAmount = SecPace.Gap };

    private WebApplicationFactory<Program> Clocked() =>
        server.App.WithWebHostBuilder(builder =>
            builder
                .ConfigureAppConfiguration(
                    (_, configuration) =>
                        configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["MorningRun:Enabled"] = "true" })
                )
                .ConfigureTestServices(services => services.AddSingleton<TimeProvider>(clock))
        );

    private static async Task<ResearchRun[]> RunsAsync(HttpClient client) =>
        await client.GetFromJsonAsync<ResearchRun[]>("/api/research/", Cancellation) ?? [];

    private static async Task<ResearchRun> UntilAsync(HttpClient client, string ticker, Func<ResearchRun, bool> done)
    {
        for (var attempt = 0; attempt < 200; attempt++)
        {
            if ((await RunsAsync(client)).SingleOrDefault(run => run.Ticker == ticker) is { } run && done(run))
            {
                return run;
            }
            await Task.Delay(TimeSpan.FromMilliseconds(50), Cancellation);
        }
        throw new TimeoutException($"The research of {ticker} did not reach the awaited state within 10 seconds.");
    }

    private static async Task AllEndedAsync(HttpClient client)
    {
        for (var attempt = 0; attempt < 400 && (await RunsAsync(client)).Any(run => run.State is ResearchRunning); attempt++)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(50), Cancellation);
        }
    }

    [Fact]
    [Trait("criterion", "AC-thesis-threads-29")]
    public async Task At_the_morning_hour_every_followed_company_researched_before_is_researched_by_the_morning_run_and_an_unfollowed_or_never_researched_one_is_not()
    {
        database.SkipWhenUnavailable();
        await using var app = Clocked();
        using var client = app.CreateClient();
        var followed = Calls.FreshTicker();
        var known = Calls.FreshTicker();
        await Calls.FollowAsync(client, followed);
        await Calls.AddAsync(client, known);
        await Calls.RunAsync(client, "stop-following-company", new { ticker = known });
        var neverResearched = Calls.FreshTicker();
        await Calls.RunAsync(client, "add-company", new { ticker = neverResearched });
        await UntilAsync(client, followed, run => run.State is not ResearchRunning);
        await UntilAsync(client, known, run => run.State is not ResearchRunning);
        await AllEndedAsync(client);
        var mornings = app.Services.GetRequiredService<MorningClock>();

        clock.Advance(mornings.Next(clock.GetUtcNow()) - clock.GetUtcNow() + TimeSpan.FromMinutes(1));

        var morning = await UntilAsync(client, followed, run => run.StartedBy == Actor.MorningRun && run.State is not ResearchRunning);
        var other = (await RunsAsync(client)).Single(run => run.Ticker == known);
        var history = await Calls.HistoryAsync(client, followed);
        var list = await client.GetFromJsonAsync<ReadingEntry[]>("/api/reading-list/", Cancellation) ?? [];
        await AllEndedAsync(client);

        Assert.Equal(Actor.Owner, other.StartedBy);
        Assert.DoesNotContain(await RunsAsync(client), run => run.Ticker == neverResearched);
        Assert.Contains(history, entry => entry is { Action: ActionName.ResearchCompany, Actor: Actor.MorningRun });
        Assert.DoesNotContain(list, entry => entry.Kind == ReadingEntryKind.Research && entry.Id == morning.Id);
        Assert.Contains(list, entry => entry.Kind == ReadingEntryKind.Research && entry.Company == known);
    }

    [Fact]
    [Trait("criterion", "AC-thesis-threads-29")]
    public async Task An_app_started_after_the_morning_hour_researches_a_followed_company_right_away()
    {
        database.SkipWhenUnavailable();
        using var before = server.App.CreateClient();
        var ticker = Calls.FreshTicker();
        await Calls.FollowAsync(before, ticker);
        await UntilAsync(before, ticker, run => run.State is not ResearchRunning);
        await AllEndedAsync(before);

        await using var app = Clocked();
        using var client = app.CreateClient();

        await UntilAsync(client, ticker, run => run.StartedBy == Actor.MorningRun && run.State is not ResearchRunning);
        await AllEndedAsync(client);
    }

    [Fact]
    [Trait("criterion", "AC-thesis-threads-30")]
    public async Task A_followed_company_never_checked_is_overdue_and_an_unfollowed_one_is_not_listed()
    {
        database.SkipWhenUnavailable();
        await using var app = Clocked();
        using var client = app.CreateClient();
        var followed = Calls.FreshTicker();
        var known = Calls.FreshTicker();
        await Calls.FollowAsync(client, followed);
        await Calls.AddAsync(client, known);
        await Calls.RunAsync(client, "stop-following-company", new { ticker = known });
        await UntilAsync(client, followed, run => run.State is not ResearchRunning);
        await AllEndedAsync(client);

        var checks = await client.GetFromJsonAsync<CompanyCheck[]>("/api/research/checks", Cancellation) ?? [];

        var check = Assert.Single(checks, company => company.Ticker == followed);
        Assert.Equal((null, true), (check.CheckedAt, check.Overdue));
        Assert.True(check.NextCheckAt > clock.GetUtcNow());
        Assert.DoesNotContain(checks, company => company.Ticker == known);
    }

    [Fact]
    [Trait("criterion", "AC-thesis-threads-40")]
    public async Task A_followed_company_researched_since_this_morning_counts_as_checked_and_one_never_researched_does_not()
    {
        database.SkipWhenUnavailable();
        const string Osprey = "OSPR";
        using var client = server.App.CreateClient();
        var firstDay = new DateOnly(2025, 1, 1);
        server.App.Twin.Tiingo.Seed(
            new TwinPrices(Osprey, [.. Enumerable.Range(0, 5000).Select(day => new TwinClose(firstDay.AddDays(day), 100m))])
        );
        var neverChecked = Calls.FreshTicker();
        await Calls.FollowAsync(client, Osprey);
        await Calls.FollowAsync(client, neverChecked);
        var researched = await UntilAsync(client, Osprey, run => run.State is not ResearchRunning);
        await AllEndedAsync(client);

        var checks = await client.GetFromJsonAsync<CompanyCheck[]>("/api/research/checks", Cancellation) ?? [];

        Assert.IsType<ResearchFinished>(researched.State);
        Assert.True(Assert.Single(checks, company => company.Ticker == Osprey).CheckedThisMorning);
        Assert.False(Assert.Single(checks, company => company.Ticker == neverChecked).CheckedThisMorning);
    }

    [Fact]
    public async Task The_owner_starts_a_research_from_the_screen_and_claude_can_on_the_owners_word()
    {
        database.SkipWhenUnavailable();
        using var client = server.App.CreateClient();
        var ticker = Calls.FreshTicker();
        await Calls.RunAsync(client, "add-company", new { ticker });

        var byScreen = await Calls.RunAsync(client, "research-company", new { ticker });
        var first = await UntilAsync(client, ticker, run => run.State is not ResearchRunning);
        var byClaude = await Calls.OwnerAsksClaudeAsync(server.App, ActionName.ResearchCompany, new { ticker });
        await UntilAsync(client, ticker, run => run.Id != first.Id && run.State is not ResearchRunning);

        Assert.Equal((true, Actor.Owner), (byScreen.IsSuccessStatusCode, first.StartedBy));
        Assert.NotEqual(true, byClaude.IsError);
    }

    [Fact]
    public void A_check_is_overdue_only_after_24_hours_without_a_finished_research()
    {
        var now = new DateTimeOffset(2026, 12, 6, 8, 0, 0, TimeSpan.Zero);
        FollowedResearch Checked(TimeSpan ago)
        {
            return new("ABCD", "Abcd", now - ago, now - ago);
        }

        Assert.False(CompanyCheck.Of(Checked(TimeSpan.FromHours(24)), now, now, now).Overdue);
        Assert.True(CompanyCheck.Of(Checked(TimeSpan.FromHours(24.1)), now, now, now).Overdue);
    }

    [Fact]
    public void A_company_counts_as_checked_this_morning_only_when_its_research_finished_at_or_after_the_morning_run_time()
    {
        var morning = new DateTimeOffset(2026, 12, 6, 5, 0, 0, TimeSpan.Zero);
        var now = morning.AddHours(2);
        static FollowedResearch Checked(DateTimeOffset? at)
        {
            return new("ABCD", "Abcd", at, at);
        }

        Assert.True(CompanyCheck.Of(Checked(morning), now, morning, now).CheckedThisMorning);
        Assert.False(CompanyCheck.Of(Checked(morning.AddMinutes(-1)), now, morning, now).CheckedThisMorning);
        Assert.False(CompanyCheck.Of(Checked(null), now, morning, now).CheckedThisMorning);
    }
}
