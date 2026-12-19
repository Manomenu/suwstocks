using System.Net.Http.Json;
using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Thesis;
using Suwstocks.Server.Tests.Knowledge;

namespace Suwstocks.Server.Tests.Thesis;

public sealed class ThesisTests(TestDatabase database, ClassServer server) : IClassFixture<ClassServer>
{
    private const string Agent = "agent";

    private TestApp App => server.App;

    private async Task<(HttpClient Client, string Ticker, long Fact)> KnownAsync()
    {
        database.SkipWhenUnavailable();
        var client = App.CreateClient();
        var ticker = Calls.FreshTicker();
        await Calls.AddAsync(client, ticker);
        var fact = await Facts.EntryOf(await Facts.ObserveAsync(client, Facts.Share(ticker, 34.5m, Facts.Filing())));
        return (client, ticker, fact.Subject?.Id ?? 0);
    }

    private static object Proposed(long fact, object? draft = null) =>
        new
        {
            change = "add",
            draft = draft ?? Calls.Assumption(),
            facts = new[] { fact },
        };

    private static async Task<long> ProposeAsync(HttpClient client, object input)
    {
        var response = await Calls.RunAsync(client, "propose-thesis-change", input, Agent);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        return (await Facts.EntryOf(response)).Subject?.Id ?? 0;
    }

    private static async Task<CompanyThesis> ThesisAsync(HttpClient client, string ticker) =>
        await client.GetFromJsonAsync<CompanyThesis>($"/api/companies/{ticker}/thesis", TestContext.Current.CancellationToken)
        ?? throw new InvalidOperationException("The thesis read returned nothing.");

    private static async Task<ThesisHistoryEntry[]> HistoryAsync(HttpClient client, string ticker) =>
        await client.GetFromJsonAsync<ThesisHistoryEntry[]>(
            $"/api/companies/{ticker}/thesis/history",
            TestContext.Current.CancellationToken
        ) ?? [];

    private static Task<HttpResponseMessage> ChangeAsync(HttpClient client, string ticker, object[] assumptions, string? sentence = null) =>
        Calls.RunAsync(
            client,
            "change-thesis",
            new
            {
                company = ticker,
                sentence,
                assumptions,
            }
        );

    private static Task<HttpResponseMessage> StateAsync(HttpClient client, long assumption, string state, long? cause = null) =>
        Calls.RunAsync(
            client,
            "change-assumption-state",
            new
            {
                assumption,
                state,
                @event = cause,
                reason = "the quarter says so",
            }
        );

    [Fact]
    public async Task A_proposal_changes_nothing_until_the_owner_accepts_it()
    {
        var (client, ticker, fact) = await KnownAsync();

        var proposal = await ProposeAsync(
            client,
            new
            {
                company = ticker,
                sentence = "Axon sells the cloud",
                assumptions = new[] { Proposed(fact) },
            }
        );
        var waiting = await ThesisAsync(client, ticker);
        await Calls.RunAsync(client, "accept-proposal", new { proposal });
        var accepted = await ThesisAsync(client, ticker);

        Assert.IsType<NoThesisYet>(waiting.Status);
        Assert.Equal([fact], Assert.Single(Assert.Single(waiting.Proposals).Edit.Assumptions).Facts);
        Assert.Equal("Axon sells the cloud", Assert.IsType<AcceptedThesis>(accepted.Status).Sentence);
        Assert.Equal(AssumptionState.Holds, Assert.Single(accepted.Assumptions).State);
        Assert.Empty(accepted.Proposals);
    }

    [Fact]
    public async Task Accepting_the_first_thesis_of_a_company_no_longer_followed_leaves_it_not_followed()
    {
        var (client, ticker, fact) = await KnownAsync();
        await Calls.RunAsync(client, "stop-following-company", new { ticker });
        var proposal = await ProposeAsync(
            client,
            new
            {
                company = ticker,
                sentence = "Axon sells the cloud",
                assumptions = new[] { Proposed(fact) },
            }
        );

        await Calls.RunAsync(client, "accept-proposal", new { proposal });

        Assert.Equal("Axon sells the cloud", Assert.IsType<AcceptedThesis>((await ThesisAsync(client, ticker)).Status).Sentence);
        Assert.False((await Calls.CompanyAsync(client, ticker))?.Followed);
    }

    [Fact]
    public async Task A_rejected_proposal_leaves_the_thesis_as_it_was_and_stays_in_its_history()
    {
        var (client, ticker, fact) = await KnownAsync();
        var proposal = await ProposeAsync(
            client,
            new
            {
                company = ticker,
                sentence = "Axon sells the cloud",
                assumptions = new[] { Proposed(fact) },
            }
        );

        await Calls.RunAsync(client, "reject-proposal", new { proposal, reason = "Marketing, not revenue." });
        var again = await Calls.RunAsync(client, "accept-proposal", new { proposal });

        Assert.Equal("proposal-unknown", await Calls.RefusalOf(again));
        var thesis = await ThesisAsync(client, ticker);
        Assert.IsType<NoThesisYet>(thesis.Status);
        Assert.Empty(thesis.Proposals);
        Assert.Equal(
            [ActionName.RejectProposal, ActionName.ProposeThesisChange],
            (await HistoryAsync(client, ticker)).Select(one => one.Entry.Action)
        );
    }

    [Fact]
    public async Task Only_the_owner_changes_the_content_of_a_thesis_and_an_agent_proposes_instead()
    {
        var (client, ticker, _) = await KnownAsync();

        var response = await Calls.RunAsync(
            client,
            "change-thesis",
            new
            {
                company = ticker,
                sentence = "Axon sells the cloud",
                assumptions = new[] { Calls.Added() },
            },
            Agent
        );

        Assert.Equal("actor-not-allowed", await Calls.RefusalOf(response));
        Assert.IsType<NoThesisYet>((await ThesisAsync(client, ticker)).Status);
    }

    [Fact]
    public async Task A_thesis_is_one_sentence_and_at_least_one_assumption()
    {
        var (client, ticker, _) = await KnownAsync();

        var withoutAssumption = await ChangeAsync(client, ticker, [], sentence: "Axon sells the cloud");
        var withoutSentence = await ChangeAsync(client, ticker, [Calls.Added()]);
        await ChangeAsync(client, ticker, [Calls.Added()], sentence: "Axon sells the cloud");
        var only = Assert.Single((await ThesisAsync(client, ticker)).Assumptions);
        var removingTheLast = await ChangeAsync(client, ticker, [new { change = "remove", assumption = only.Id }]);

        Assert.Equal("thesis-incomplete", await Calls.RefusalOf(withoutAssumption));
        Assert.Equal("thesis-incomplete", await Calls.RefusalOf(withoutSentence));
        Assert.Equal("thesis-incomplete", await Calls.RefusalOf(removingTheLast));
    }

    public static TheoryData<string, object> Wrong =>
        new()
        {
            {
                "assumption-incomplete",
                new
                {
                    kind = "must-happen",
                    claim = "Cloud grows",
                    watch = new { @event = "legal" },
                    threshold = " ",
                    horizon = "2027",
                }
            },
            {
                "assumption-incomplete",
                new
                {
                    claim = "Cloud grows",
                    watch = new { @event = "legal" },
                    threshold = "a ruling",
                    horizon = "2027",
                }
            },
            { "watch-invalid", Draft(new { }) },
            { "watch-invalid", Draft(new { indicator = "revenue-engine-growth" }) },
            {
                "watch-invalid",
                Draft(
                    new
                    {
                        indicator = "revenue-engine-growth",
                        subject = new { name = "Chmura" },
                        @event = "legal",
                    }
                )
            },
            { "watch-invalid", Draft(new { indicator = "net-debt", subject = new { name = "Chmura" } }) },
            {
                "watch-invalid",
                Draft(
                    new
                    {
                        indicator = "revenue-engine-growth",
                        subject = new { name = "Chmura" },
                        period = "Q3",
                    }
                )
            },
            { "watch-invalid", Draft(new { @event = "legal", period = "2025" }) },
        };

    private static object Draft(object watch) =>
        new
        {
            kind = "must-not-happen",
            claim = "No ban",
            watch,
            threshold = "a ruling",
            horizon = "2027",
        };

    [Theory]
    [MemberData(nameof(Wrong))]
    public async Task An_assumption_with_a_blank_field_or_looking_at_nothing_knowable_is_refused(string reason, object draft)
    {
        var (client, ticker, _) = await KnownAsync();

        var response = await ChangeAsync(client, ticker, [Calls.Added(draft)], sentence: "Axon sells the cloud");

        Assert.Equal(reason, await Calls.RefusalOf(response));
        Assert.Empty((await ThesisAsync(client, ticker)).Assumptions);
    }

    [Fact]
    public async Task An_assumption_may_look_at_any_period_of_a_fact_a_given_period_or_an_event_kind()
    {
        var (client, ticker, _) = await KnownAsync();

        var response = await ChangeAsync(
            client,
            ticker,
            [
                Calls.Added(),
                Calls.Added(Draft(new { indicator = "net-debt", period = "2025-q3" })),
                Calls.Added(Draft(new { @event = "legal" })),
            ],
            sentence: "Axon sells the cloud"
        );

        Assert.True(response.IsSuccessStatusCode);
        Assert.Equal(
            [
                (null, null),
                ("2025-Q3", null),
                (null, (Suwstocks.Ontology.Knowledge.EventKind?)Suwstocks.Ontology.Knowledge.EventKind.Legal),
            ],
            (await ThesisAsync(client, ticker)).Assumptions.Select(one => (one.Watch.Period, one.Watch.Event))
        );
    }

    [Fact]
    public async Task A_proposed_assumption_names_facts_of_the_same_company()
    {
        var (client, ticker, _) = await KnownAsync();
        var (_, _, foreign) = await KnownAsync();

        var withoutFacts = await Calls.RunAsync(
            client,
            "propose-thesis-change",
            new
            {
                company = ticker,
                sentence = "Axon sells the cloud",
                assumptions = new[] { Calls.Added() },
            },
            Agent
        );
        var withForeignFact = await Calls.RunAsync(
            client,
            "propose-thesis-change",
            new
            {
                company = ticker,
                sentence = "Axon sells the cloud",
                assumptions = new[] { Proposed(foreign) },
            },
            Agent
        );

        Assert.Equal("basis-missing", await Calls.RefusalOf(withoutFacts));
        Assert.Equal("basis-unknown", await Calls.RefusalOf(withForeignFact));
        Assert.Empty((await ThesisAsync(client, ticker)).Proposals);
    }

    [Fact]
    public async Task Rewording_keeps_the_assumption_its_state_and_history_and_replacing_starts_a_new_one()
    {
        var (client, ticker, _) = await KnownAsync();
        await ChangeAsync(client, ticker, [Calls.Added(), Calls.Added(Calls.Assumption("Drones become a line"))], sentence: "Axon");
        var (first, second) = (await ThesisAsync(client, ticker)).Assumptions switch
        {
            [var one, var two] => (one.Id, two.Id),
            _ => throw new InvalidOperationException("Two assumptions were added."),
        };
        await StateAsync(client, first, "under-pressure");

        await ChangeAsync(
            client,
            ticker,
            [
                new
                {
                    change = "reword",
                    assumption = first,
                    draft = Calls.Assumption("Cloud grows faster than cameras"),
                },
                new
                {
                    change = "replace",
                    assumption = second,
                    draft = Calls.Assumption("Drones are sold apart"),
                },
            ]
        );
        var thesis = await ThesisAsync(client, ticker);
        var history = await HistoryAsync(client, ticker);

        Assert.Equal(
            [
                (first, "Cloud grows faster than cameras", AssumptionState.UnderPressure),
                (thesis.Assumptions[1].Id, "Drones are sold apart", AssumptionState.Holds),
            ],
            thesis.Assumptions.Select(one => (one.Id, one.Claim, one.State))
        );
        Assert.NotEqual(second, thesis.Assumptions[1].Id);
        Assert.Equal(
            [ActionName.ChangeThesis, ActionName.ChangeAssumptionState, ActionName.ChangeThesis],
            history.Where(one => one.Concerns.Contains(first)).Select(one => one.Entry.Action)
        );
        Assert.Single(history, one => one.Concerns.Contains(thesis.Assumptions[1].Id));
    }

    [Fact]
    public async Task Only_the_owner_changes_a_state_which_names_the_event_that_caused_it_and_cannot_repeat_the_state()
    {
        var (client, ticker, _) = await KnownAsync();
        await ChangeAsync(client, ticker, [Calls.Added()], sentence: "Axon");
        var assumption = Assert.Single((await ThesisAsync(client, ticker)).Assumptions).Id;
        var cause = await Facts.EntryOf(
            await Calls.RunAsync(
                client,
                "record-event",
                new
                {
                    company = ticker,
                    kind = "legal",
                    title = "Court admits a class action",
                    occurredOn = "2025-10-01",
                    source = Facts.Filing(),
                },
                Agent
            )
        );

        var byAgent = await Calls.RunAsync(client, "change-assumption-state", new { assumption, state = "broken" }, Agent);
        await StateAsync(client, assumption, "broken", cause.Subject?.Id);
        var again = await StateAsync(client, assumption, "broken");

        Assert.Equal("actor-not-allowed", await Calls.RefusalOf(byAgent));
        Assert.Equal("state-unchanged", await Calls.RefusalOf(again));
        var state = Assert.Single(await HistoryAsync(client, ticker), one => one.State is not null).State;
        Assert.Equal(
            (AssumptionState.Broken, cause.Subject?.Id, "Court admits a class action"),
            (state?.State, state?.Event, state?.EventTitle)
        );
    }

    [Fact]
    public async Task A_broken_assumption_marks_the_thesis_for_rethinking_until_the_owner_changes_the_thesis()
    {
        database.SkipWhenUnavailable();
        using var client = App.CreateClient();
        var ticker = Calls.FreshTicker();
        await Calls.FollowAsync(client, ticker);
        var assumption = Assert.Single((await ThesisAsync(client, ticker)).Assumptions).Id;

        await StateAsync(client, assumption, "broken");
        var broken = await ThesisAsync(client, ticker);
        await ChangeAsync(client, ticker, [], sentence: "Axon, rethought");
        var changed = await ThesisAsync(client, ticker);

        Assert.True(broken.Rethink);
        Assert.False(changed.Rethink);
        Assert.Equal(AssumptionState.Broken, Assert.Single(changed.Assumptions).State);
    }

    [Fact]
    public async Task No_thesis_is_a_result_with_its_reason_until_a_thesis_is_accepted()
    {
        var (client, ticker, _) = await KnownAsync();

        var withoutReason = await Calls.RunAsync(client, "report-no-thesis", new { company = ticker }, Agent);
        await Calls.RunAsync(client, "report-no-thesis", new { company = ticker, reason = "Nothing here can be disproved" }, Agent);
        var none = await ThesisAsync(client, ticker);
        await ChangeAsync(client, ticker, [Calls.Added()], sentence: "Axon");
        var after = await Calls.RunAsync(client, "report-no-thesis", new { company = ticker, reason = "Still nothing" }, Agent);

        Assert.Equal("reason-missing", await Calls.RefusalOf(withoutReason));
        Assert.Equal(new NoThesisSeen("Nothing here can be disproved"), none.Status);
        Assert.IsType<AcceptedThesis>((await ThesisAsync(client, ticker)).Status);
        Assert.Equal("thesis-accepted", await Calls.RefusalOf(after));
    }

    [Fact]
    public async Task A_waiting_proposal_the_thesis_has_outgrown_is_refused_and_changes_nothing()
    {
        var (client, ticker, fact) = await KnownAsync();
        await ChangeAsync(client, ticker, [Calls.Added(), Calls.Added(Calls.Assumption("Drones"))], sentence: "Axon");
        var drones = (await ThesisAsync(client, ticker)).Assumptions[1].Id;
        var proposal = await ProposeAsync(
            client,
            new { company = ticker, assumptions = new object[] { new { change = "remove", assumption = drones }, Proposed(fact) } }
        );
        await ChangeAsync(client, ticker, [new { change = "remove", assumption = drones }]);

        var accepted = await Calls.RunAsync(client, "accept-proposal", new { proposal });

        Assert.Equal("assumption-unknown", await Calls.RefusalOf(accepted));
        Assert.Single((await ThesisAsync(client, ticker)).Assumptions);
        Assert.Single((await ThesisAsync(client, ticker)).Proposals);
    }
}
