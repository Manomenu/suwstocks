using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Companies;
using Suwstocks.Ontology.Knowledge;

namespace Suwstocks.Server.Tests.Knowledge;

public sealed class ObservationTests(TestDatabase database, ClassServer server) : IClassFixture<ClassServer>
{
    private TestApp App => server.App;

    private async Task<(HttpClient Client, string Ticker)> CompanyAsync()
    {
        database.SkipWhenUnavailable();
        var client = App.CreateClient();
        var ticker = Calls.FreshTicker();
        await Calls.AddAsync(client, ticker);
        return (client, ticker);
    }

    [Fact]
    public async Task An_observation_without_a_source_is_refused_and_changes_nothing()
    {
        var (client, ticker) = await CompanyAsync();

        var response = await Facts.ObserveAsync(client, Facts.Share(ticker, 34.5m, source: null));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("source-missing", await Calls.RefusalOf(response));
        Assert.Empty((await Facts.KnowledgeAsync(client, ticker)).RevenueEngines);
        Assert.Single(await Calls.HistoryWithoutResearchAsync(client, ticker));
    }

    [Theory]
    [InlineData("not a url", "source-invalid")]
    [InlineData("ftp://example.com/report.pdf", "source-invalid")]
    [InlineData("https://www.reddit.com/r/stocks/comments/abc", null)]
    public async Task A_source_needs_an_absolute_http_url_and_a_forum_is_one(string url, string? refusal)
    {
        var (client, ticker) = await CompanyAsync();
        var source = new
        {
            url,
            kind = "press",
            title = "post",
            publishedOn = "2025-10-28",
            evidence = new { kind = "quote", words = "The figure as the document states it." },
        };

        var response = await Facts.ObserveAsync(client, Facts.Share(ticker, 34.5m, source));

        Assert.Equal(refusal, await Calls.RefusalOf(response));
    }

    [Theory]
    [InlineData("revenue-engine-share", "Chmura", null, "2025-Q3", "{\"text\":\"dużo\"}", "value-invalid")]
    [InlineData("revenue-engine-share", "Chmura", null, null, "{\"number\":34.5}", "period-invalid")]
    [InlineData("revenue-engine-payer", "Chmura", null, "2025", "{\"text\":\"policja\"}", "period-invalid")]
    [InlineData("initiative-stage", "Drony", null, "2025-Q3", "{\"stage\":\"announced\"}", "period-invalid")]
    [InlineData("revenue-engine-payer", null, null, null, "{\"text\":\"policja\"}", "subject-invalid")]
    [InlineData("net-debt", "Chmura", null, "2025", "{\"number\":10}", "subject-invalid")]
    [InlineData("competitor-strength", "Motorola", "TOOLONGX", null, "{\"text\":\"radio\"}", "subject-invalid")]
    [InlineData("shares-outstanding", null, null, "2025", "{\"number\":1.5}", "value-invalid")]
    [InlineData("leader-since", null, null, null, "{\"number\":20}", "value-invalid")]
    [InlineData("cost-line-share", "Płace", null, "2025-Q3", "{\"number\":-1}", "value-invalid")]
    [InlineData("operating-margin", null, null, "2025-Q3", "{\"number\":-12.5}", null)]
    public async Task A_value_is_checked_against_its_indicator(
        string indicator,
        string? subject,
        string? subjectTicker,
        string? period,
        string value,
        string? refusal
    )
    {
        var (client, ticker) = await CompanyAsync();

        var response = await Facts.ObserveAsync(
            client,
            new
            {
                company = ticker,
                indicator,
                subject = subject is null ? null : new { name = subject, ticker = subjectTicker },
                period,
                value = JsonDocument.Parse(value).RootElement,
                source = Facts.Filing(),
            }
        );

        Assert.Equal(refusal, await Calls.RefusalOf(response));
    }

    [Fact]
    public async Task A_competitor_may_not_be_the_company_itself()
    {
        var (client, ticker) = await CompanyAsync();

        var response = await Facts.ObserveAsync(
            client,
            new
            {
                company = ticker,
                indicator = "competitor-strength",
                subject = new { name = "Itself", ticker },
                value = new { text = "everything" },
                source = Facts.Press(),
            }
        );

        Assert.Equal("subject-invalid", await Calls.RefusalOf(response));
    }

    [Fact]
    public async Task The_same_value_from_another_source_joins_the_observation_and_a_new_value_supersedes_it()
    {
        var (client, ticker) = await CompanyAsync();

        await Facts.ObserveAsync(client, Facts.Share(ticker, 34.5m, Facts.Filing("first")));
        await Facts.ObserveAsync(client, Facts.Share(ticker, 34.50m, Facts.Filing("second")));
        var joined = Facts.ShareSlot(await Facts.KnowledgeAsync(client, ticker));
        await Facts.ObserveAsync(client, Facts.Share(ticker, 36m, Facts.Filing("third")));
        var replaced = Facts.ShareSlot(await Facts.KnowledgeAsync(client, ticker));

        Assert.Equal(2, Assert.Single(joined.Observations).Sources.Count);
        Assert.Equal(
            [(34.5m, ObservationStatus.Superseded), (36m, ObservationStatus.Current)],
            replaced.Observations.Select(observation => (Assert.IsType<NumberValue>(observation.Value).Number, observation.Status))
        );
    }

    [Fact]
    public async Task A_primary_source_wins_over_the_press_whichever_came_first()
    {
        var (client, ticker) = await CompanyAsync();

        await Facts.ObserveAsync(client, Facts.Share(ticker, 30m, Facts.Press("early")));
        await Facts.ObserveAsync(client, Facts.Share(ticker, 34.5m, Facts.Filing()));
        await Facts.ObserveAsync(client, Facts.Share(ticker, 40m, Facts.Press("late")));
        var slot = Facts.ShareSlot(await Facts.KnowledgeAsync(client, ticker));

        Assert.Equal(
            [(30m, ObservationStatus.Superseded), (34.5m, ObservationStatus.Current), (40m, ObservationStatus.Disputed)],
            slot.Observations.Select(observation => (Assert.IsType<NumberValue>(observation.Value).Number, observation.Status))
        );
    }

    [Fact]
    public async Task Knowledge_as_of_a_moment_shows_what_was_recorded_by_then()
    {
        var (client, ticker) = await CompanyAsync();

        var first = await Facts.EntryOf(await Facts.ObserveAsync(client, Facts.Share(ticker, 34.5m, Facts.Filing("first"))));
        await Facts.ObserveAsync(client, Facts.Share(ticker, 36m, Facts.Filing("second")));
        var then = Facts.ShareSlot(await Facts.KnowledgeAsync(client, ticker, first.At));
        var before = await Facts.KnowledgeAsync(client, ticker, first.At.AddTicks(-10));

        Assert.Equal(34.5m, Assert.IsType<NumberValue>(Assert.Single(then.Observations).Value).Number);
        Assert.Empty(before.RevenueEngines);
    }

    [Fact]
    public async Task The_journal_entry_names_the_agent_and_the_observation_it_recorded()
    {
        var (client, ticker) = await CompanyAsync();

        var entry = await Facts.EntryOf(
            await Facts.ObserveAsync(
                client,
                new
                {
                    company = ticker,
                    indicator = "leader",
                    value = new { text = "Rick Smith" },
                    source = Facts.Filing(),
                    reason = "proxy statement",
                }
            )
        );
        var leader = (await Facts.KnowledgeAsync(client, ticker)).Management.Single(slot => slot.Indicator == Indicator.Leader);

        Assert.Equal(Actor.Agent, entry.Actor);
        Assert.Equal(new JournalSubject(JournalSubjectKind.Observation, Assert.Single(leader.Observations).Id), entry.Subject);
        Assert.Equal("proxy statement", entry.Reason);
    }

    [Fact]
    public async Task A_new_leader_is_a_management_change_event_with_the_same_source()
    {
        var (client, ticker) = await CompanyAsync();

        await Facts.ObserveAsync(
            client,
            new
            {
                company = ticker,
                indicator = "leader",
                value = new { text = "Rick Smith" },
                source = Facts.Filing("2024"),
            }
        );
        var events = await Facts.EventsAsync(client, ticker);
        await Facts.ObserveAsync(
            client,
            new
            {
                company = ticker,
                indicator = "leader",
                value = new { text = "Jane Doe" },
                source = Facts.Filing("2025"),
            }
        );
        var changed = await Facts.EventsAsync(client, ticker);

        Assert.Empty(events);
        var change = Assert.Single(changed);
        Assert.Equal((EventKind.ManagementChange, "Jane Doe", true), (change.Kind, change.Title, change.Confirmed));
        Assert.Equal("2025", Assert.Single(change.Sources).Title);
    }

    [Fact]
    public async Task A_leader_change_first_reported_by_the_press_is_confirmed_by_a_later_filing()
    {
        var (client, ticker) = await CompanyAsync();
        foreach (
            var (leader, source) in new[]
            {
                ("Rick Smith", Facts.Filing("2024")),
                ("Jane Doe", Facts.Press()),
                ("Jane Doe", Facts.Filing("2025")),
            }
        )
        {
            await Facts.ObserveAsync(
                client,
                new
                {
                    company = ticker,
                    indicator = "leader",
                    value = new { text = leader },
                    source,
                }
            );
        }

        var change = Assert.Single(await Facts.EventsAsync(client, ticker));

        Assert.Equal(("Jane Doe", true, 2), (change.Title, change.Confirmed, change.Sources.Count));
    }

    [Fact]
    public async Task An_observation_without_its_indicator_is_refused()
    {
        var (client, ticker) = await CompanyAsync();

        var response = await Facts.ObserveAsync(
            client,
            new
            {
                company = ticker,
                value = new { text = "Rick Smith" },
                source = Facts.Filing(),
            }
        );

        Assert.Equal("indicator-missing", await Calls.RefusalOf(response));
    }

    [Fact]
    public async Task A_competitor_named_by_two_companies_exists_once_and_knows_both()
    {
        var (client, ticker) = await CompanyAsync();
        var other = Calls.FreshTicker();
        await Calls.AddAsync(client, other);
        var rival = Calls.FreshTicker();

        foreach (var company in new[] { ticker, other })
        {
            await Facts.ObserveAsync(
                client,
                new
                {
                    company,
                    indicator = "competitor-strength",
                    subject = new { name = "Rival Corp", ticker = rival },
                    value = new { text = "wider radio offer" },
                    source = Facts.Press(),
                }
            );
        }
        var companies = await client.GetFromJsonAsync<Company[]>("/api/companies", TestContext.Current.CancellationToken);
        var rivalKnowledge = await Facts.KnowledgeAsync(client, rival);

        Assert.Equal(new Company(rival, rival, Followed: false), Assert.Single(companies ?? [], company => company.Ticker == rival));
        Assert.Equal(new[] { ticker, other }.Order(), rivalKnowledge.CompetitorOf.Select(company => company.Ticker).Order());
    }

    [Fact]
    public async Task The_owner_records_observations_but_not_events()
    {
        var (client, ticker) = await CompanyAsync();

        var observation = await Facts.ObserveAsync(client, Facts.Share(ticker, 34.5m, Facts.Filing()), actor: null);
        var @event = await Calls.RunAsync(
            client,
            "record-event",
            new
            {
                company = ticker,
                kind = "legal",
                title = "Pozew",
                occurredOn = "2025-10-01",
                source = Facts.Press(),
            }
        );

        Assert.Equal(HttpStatusCode.OK, observation.StatusCode);
        Assert.Equal("actor-not-allowed", await Calls.RefusalOf(@event));
    }
}
