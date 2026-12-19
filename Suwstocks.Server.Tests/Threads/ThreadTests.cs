using System.Net.Http.Json;
using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Thesis;
using Suwstocks.Ontology.Threads;
using Suwstocks.Server.Tests.Knowledge;

namespace Suwstocks.Server.Tests.Threads;

public sealed class ThreadTests(TestDatabase database, ClassServer server) : IClassFixture<ClassServer>
{
    private const string Agent = "agent";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private async Task<(HttpClient Client, string Ticker, long Assumption)> FollowedAsync()
    {
        database.SkipWhenUnavailable();
        var client = server.App.CreateClient();
        var ticker = Calls.FreshTicker();
        await Calls.FollowAsync(client, ticker);
        var thesis = await client.GetFromJsonAsync<CompanyThesis>($"/api/companies/{ticker}/thesis", Cancellation);
        return (client, ticker, Assert.Single(thesis?.Assumptions ?? []).Id);
    }

    private static async Task<long> EventAsync(HttpClient client, string ticker, string title = "Pozew o rynek kamer")
    {
        var response = await Calls.RunAsync(
            client,
            "record-event",
            new
            {
                company = ticker,
                kind = "legal",
                title,
                occurredOn = "2025-10-01",
                source = Facts.Filing(),
            },
            Agent
        );
        return (await Facts.EntryOf(response)).Subject?.Id ?? 0;
    }

    private static Task<HttpResponseMessage> VerdictAsync(
        HttpClient client,
        long @event,
        string verdict,
        long? assumption = null,
        string? actor = Agent
    ) =>
        Calls.RunAsync(
            client,
            "assign-verdict",
            new
            {
                @event,
                verdict,
                assumption,
                reason = "the filing says so",
            },
            actor
        );

    private static async Task<long> ThreadOf(HttpResponseMessage opened, HttpClient client, string ticker)
    {
        Assert.True(opened.IsSuccessStatusCode, await opened.Content.ReadAsStringAsync(Cancellation));
        return (await ThreadsAsync(client, ticker)).Threads[0].Id;
    }

    private static Task<HttpResponseMessage> OpenAsync(
        HttpClient client,
        long @event,
        long? assumption,
        string title = "Pozew",
        object? proposal = null,
        string? state = null
    ) =>
        Calls.RunAsync(
            client,
            "open-thread",
            new
            {
                @event,
                assumption,
                proposal,
                state,
                title,
                summary = "Sąd przyjął pozew.",
            },
            Agent
        );

    private static Task<HttpResponseMessage> ExtendAsync(
        HttpClient client,
        long thread,
        long @event,
        string summary,
        object? proposal = null,
        string? state = null
    ) =>
        Calls.RunAsync(
            client,
            "extend-thread",
            new
            {
                thread,
                @event,
                summary,
                proposal,
                state,
            },
            Agent
        );

    private static async Task<CompanyThreads> ThreadsAsync(HttpClient client, string ticker) =>
        await client.GetFromJsonAsync<CompanyThreads>($"/api/companies/{ticker}/threads", Cancellation)
        ?? throw new InvalidOperationException("The threads read returned nothing.");

    private static async Task<ReadingEntry[]> ListOf(HttpClient client, string ticker) =>
        [
            .. (await client.GetFromJsonAsync<ReadingEntry[]>("/api/reading-list/", Cancellation) ?? []).Where(entry =>
                entry.Company == ticker && entry.Kind != ReadingEntryKind.Research
            ),
        ];

    private static Task<HttpResponseMessage> MarkAsync(HttpClient client, string action, string kind, long id) =>
        Calls.RunAsync(client, action, new { kind, id });

    [Fact]
    public async Task A_verdict_leaves_the_state_and_the_thread_of_its_assumption_proposes_the_state_which_changes_when_the_owner_accepts()
    {
        var (client, ticker, assumption) = await FollowedAsync();
        var @event = await EventAsync(client, ticker);

        var judged = await VerdictAsync(client, @event, "pressures", assumption);
        var opened = await OpenAsync(client, @event, assumption, state: "under-pressure");

        Assert.True(judged.IsSuccessStatusCode, await judged.Content.ReadAsStringAsync(Cancellation));
        Assert.True(opened.IsSuccessStatusCode, await opened.Content.ReadAsStringAsync(Cancellation));
        Assert.Equal(AssumptionState.Holds, await StateAsync(client, ticker));
        var entry = Assert.Single(await ListOf(client, ticker));
        var proposed = entry.Proposal?.Edit.State;
        Assert.Equal(
            (assumption, AssumptionState.UnderPressure, @event),
            (proposed?.Assumption, proposed?.State, proposed?.Events.Single())
        );
        var direct = await Calls.RunAsync(client, "change-assumption-state", new { assumption, state = "broken" }, Agent);
        Assert.Equal("actor-not-allowed", await Calls.RefusalOf(direct));
        var other = await EventAsync(client, ticker, "Inny");
        await VerdictAsync(client, other, "supports", assumption);
        Assert.Equal("state-unchanged", await Calls.RefusalOf(await OpenAsync(client, other, assumption, "Inny", state: "holds")));

        var accepted = await Calls.RunAsync(client, "accept-proposal", new { proposal = entry.Proposal?.Id });

        Assert.True(accepted.IsSuccessStatusCode, await accepted.Content.ReadAsStringAsync(Cancellation));
        Assert.Equal(AssumptionState.UnderPressure, await StateAsync(client, ticker));
        var history = await client.GetFromJsonAsync<ThesisHistoryEntry[]>($"/api/companies/{ticker}/thesis/history", Cancellation);
        var change = Assert.Single(history ?? [], one => one.State is not null);
        Assert.Equal((Actor.Owner, @event), (change.Entry.Actor, change.State?.Event));
        var trigger = Assert.Single((await ThreadsAsync(client, ticker)).Triggers, one => one.Event == @event);
        Assert.Equal(
            (VerdictKind.Pressures, TriggerOutcome.Accepted, AssumptionState.UnderPressure),
            (trigger.Verdict, trigger.Outcome, trigger.State)
        );
    }

    private static async Task<AssumptionState> StateAsync(HttpClient client, string ticker) =>
        Assert.Single((await ThesisOf(client, ticker)).Assumptions).State;

    private static async Task<CompanyThesis> ThesisOf(HttpClient client, string ticker) =>
        await client.GetFromJsonAsync<CompanyThesis>($"/api/companies/{ticker}/thesis", Cancellation)
        ?? throw new InvalidOperationException("The thesis read returned nothing.");

    [Fact]
    public async Task A_later_event_rewords_the_waiting_state_and_a_rejected_one_keeps_the_state_and_the_thread_open()
    {
        var (client, ticker, assumption) = await FollowedAsync();
        var first = await EventAsync(client, ticker);
        await VerdictAsync(client, first, "pressures", assumption);
        var thread = await ThreadOf(await OpenAsync(client, first, assumption, state: "under-pressure"), client, ticker);
        var second = await EventAsync(client, ticker, "Sąd dopuścił pozew zbiorowy");
        await VerdictAsync(client, second, "breaks", assumption);

        var extended = await ExtendAsync(client, thread, second, "Sąd dopuścił pozew zbiorowy.", state: "broken");

        Assert.True(extended.IsSuccessStatusCode, await extended.Content.ReadAsStringAsync(Cancellation));
        var proposal = Assert.Single((await ThesisOf(client, ticker)).Proposals);
        Assert.Equal(AssumptionState.Broken, proposal.Edit.State?.State);
        Assert.Equal([first, second], proposal.Edit.State?.Events.ToArray() ?? []);

        var rejected = await Calls.RunAsync(
            client,
            "reject-proposal",
            new { proposal = proposal.Id, reason = "One lawsuit does not break it." }
        );

        Assert.True(rejected.IsSuccessStatusCode, await rejected.Content.ReadAsStringAsync(Cancellation));
        Assert.Equal(AssumptionState.Holds, await StateAsync(client, ticker));
        Assert.Null(Assert.Single((await ThreadsAsync(client, ticker)).Threads).ClosedAs);
        Assert.All((await ThreadsAsync(client, ticker)).Triggers, trigger => Assert.Equal(TriggerOutcome.Rejected, trigger.Outcome));
    }

    [Fact]
    public async Task A_later_event_that_proposes_the_current_state_withdraws_the_waiting_proposal_and_joins_the_thread()
    {
        var (client, ticker, assumption) = await FollowedAsync();
        var first = await EventAsync(client, ticker);
        await VerdictAsync(client, first, "pressures", assumption);
        var thread = await ThreadOf(await OpenAsync(client, first, assumption, state: "under-pressure"), client, ticker);
        var second = await EventAsync(client, ticker, "Pozew wycofany");
        await VerdictAsync(client, second, "supports", assumption);

        var extended = await ExtendAsync(client, thread, second, "Pozew wycofany.", state: "holds");

        Assert.True(extended.IsSuccessStatusCode, await extended.Content.ReadAsStringAsync(Cancellation));
        var thesis = await ThesisOf(client, ticker);
        Assert.Empty(thesis.Proposals);
        Assert.Equal(AssumptionState.Holds, Assert.Single(thesis.Assumptions).State);
        var threads = await ThreadsAsync(client, ticker);
        Assert.Equal(2, Assert.Single(threads.Threads).Timeline.Count);
        Assert.All(threads.Triggers, trigger => Assert.Equal(TriggerOutcome.None, trigger.Outcome));
    }

    [Fact]
    public async Task Two_threads_may_propose_the_same_state_and_accepting_one_accepts_the_other()
    {
        var (client, ticker, assumption) = await FollowedAsync();
        foreach (var title in new[] { "Pozew", "Regulator" })
        {
            var @event = await EventAsync(client, ticker, title);
            await VerdictAsync(client, @event, "pressures", assumption);
            await OpenAsync(client, @event, assumption, title, state: "under-pressure");
        }
        var proposals = (await ThesisOf(client, ticker)).Proposals;
        Assert.Equal(2, proposals.Count);

        await Calls.RunAsync(client, "accept-proposal", new { proposal = proposals[0].Id });

        var thesis = await ThesisOf(client, ticker);
        Assert.Empty(thesis.Proposals);
        Assert.Equal(AssumptionState.UnderPressure, Assert.Single(thesis.Assumptions).State);
        Assert.All((await ThreadsAsync(client, ticker)).Triggers, trigger => Assert.Equal(TriggerOutcome.Accepted, trigger.Outcome));
    }

    [Fact]
    public async Task A_verdict_needs_an_accepted_thesis_and_a_thread_outside_it_opens_with_a_proposal_that_follows_from_its_event()
    {
        var (client, ticker, _) = await FollowedAsync();
        var known = Calls.FreshTicker();
        await Calls.AddAsync(client, known);
        var unjudged = await EventAsync(client, known);
        var @event = await EventAsync(client, ticker, "Konkurent wchodzi w chmurę");

        Assert.Equal("thesis-missing", await Calls.RefusalOf(await VerdictAsync(client, unjudged, "noise")));
        Assert.True((await VerdictAsync(client, @event, "outside-thesis")).IsSuccessStatusCode);
        Assert.Equal("thread-incomplete", await Calls.RefusalOf(await OpenAsync(client, @event, null, "Konkurent")));
        var response = await OpenAsync(client, @event, null, "Konkurent", Calls.Assumption("Policja nie odchodzi do konkurenta"));

        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync(Cancellation));
        var thesis = await client.GetFromJsonAsync<CompanyThesis>($"/api/companies/{ticker}/thesis", Cancellation);
        var proposed = Assert.Single(Assert.Single(thesis?.Proposals ?? []).Edit.Assumptions);
        Assert.Equal(("Policja nie odchodzi do konkurenta", @event), (proposed.Claim, Assert.Single(proposed.Events)));
    }

    [Fact]
    public async Task A_thread_follows_one_story_and_shows_once_on_the_reading_list()
    {
        var (client, ticker, assumption) = await FollowedAsync();
        var first = await EventAsync(client, ticker);
        var noise = await EventAsync(client, ticker, "Wyprzedaż sektora");
        await VerdictAsync(client, first, "pressures", assumption);
        await VerdictAsync(client, noise, "noise");

        Assert.Equal("verdict-missing", await Calls.RefusalOf(await OpenAsync(client, noise, null)));
        var thread = await ThreadOf(await OpenAsync(client, first, assumption), client, ticker);
        Assert.Equal("event-in-thread", await Calls.RefusalOf(await OpenAsync(client, first, assumption)));
        var second = await EventAsync(client, ticker, "Sąd dopuścił pozew zbiorowy");
        await VerdictAsync(client, second, "supports", assumption);
        var extended = await ExtendAsync(client, thread, second, "Sąd dopuścił pozew zbiorowy.");

        Assert.True(extended.IsSuccessStatusCode, await extended.Content.ReadAsStringAsync(Cancellation));
        var shown = Assert.Single((await ThreadsAsync(client, ticker)).Threads);
        Assert.Equal([second, first], [.. shown.Timeline.Select(entry => entry.Event)]);
        var entry = Assert.Single(await ListOf(client, ticker));
        Assert.Equal(
            (ReadingEntryKind.Thread, thread, VerdictKind.Supports, AssumptionState.Holds),
            (entry.Kind, entry.Id, entry.Thread?.Verdict, (entry.Thread?.Pin as ReadingAssumptionPin)?.State)
        );
    }

    [Fact]
    public async Task A_read_thread_leaves_the_list_until_it_develops_and_marking_it_unread_brings_it_back()
    {
        var (client, ticker, assumption) = await FollowedAsync();
        var first = await EventAsync(client, ticker);
        await VerdictAsync(client, first, "supports", assumption);
        var thread = await ThreadOf(await OpenAsync(client, first, assumption), client, ticker);

        Assert.True((await MarkAsync(client, "mark-as-read", "thread", thread)).IsSuccessStatusCode);
        Assert.Empty(await ListOf(client, ticker));
        Assert.True((await MarkAsync(client, "mark-as-unread", "thread", thread)).IsSuccessStatusCode);
        Assert.Single(await ListOf(client, ticker));
        await MarkAsync(client, "mark-as-read", "thread", thread);
        var second = await EventAsync(client, ticker, "Ugoda");
        await VerdictAsync(client, second, "supports", assumption);
        await ExtendAsync(client, thread, second, "Strony zawarły ugodę.");

        Assert.Single(await ListOf(client, ticker));
        Assert.Equal(
            "actor-not-allowed",
            await Calls.RefusalOf(await Calls.RunAsync(client, "mark-as-read", new { kind = "thread", id = thread }, Agent))
        );
    }

    [Fact]
    public async Task Only_the_owner_closes_a_thread_as_noise_a_later_event_does_not_reopen_it_and_reopening_brings_it_back()
    {
        var (client, ticker, assumption) = await FollowedAsync();
        var first = await EventAsync(client, ticker);
        await VerdictAsync(client, first, "supports", assumption);
        var thread = await ThreadOf(await OpenAsync(client, first, assumption), client, ticker);

        var byAgent = await Calls.RunAsync(client, "close-thread", new { thread, @as = "noise" }, Agent);
        Assert.Equal("actor-not-allowed", await Calls.RefusalOf(byAgent));
        Assert.True((await Calls.RunAsync(client, "close-thread", new { thread, @as = "noise" })).IsSuccessStatusCode);
        Assert.Empty(await ListOf(client, ticker));
        var later = await EventAsync(client, ticker, "Kolejny artykuł");
        await VerdictAsync(client, later, "supports", assumption);
        Assert.Equal("thread-closed", await Calls.RefusalOf(await ExtendAsync(client, thread, later, "Znowu o tym samym.")));

        Assert.True((await Calls.RunAsync(client, "reopen-thread", new { thread })).IsSuccessStatusCode);
        Assert.Single(await ListOf(client, ticker));
        Assert.Null(Assert.Single((await ThreadsAsync(client, ticker)).Threads).ClosedAs);
    }

    [Fact]
    public async Task A_changed_verdict_replaces_the_current_one_and_the_previous_stays_in_the_history()
    {
        var (client, ticker, assumption) = await FollowedAsync();
        var @event = await EventAsync(client, ticker);
        await VerdictAsync(client, @event, "pressures", assumption);

        Assert.Equal("verdict-unchanged", await Calls.RefusalOf(await VerdictAsync(client, @event, "pressures", assumption)));
        var changed = await VerdictAsync(client, @event, "supports", assumption, actor: null);

        Assert.True(changed.IsSuccessStatusCode, await changed.Content.ReadAsStringAsync(Cancellation));
        var read = (await ThreadsAsync(client, ticker)).Verdicts;
        var verdict = Assert.Single(read, one => one.ReplacedAt is null);
        Assert.Equal((VerdictKind.Supports, Actor.Owner), (verdict.Kind, verdict.By));
        var replaced = Assert.Single(read, one => one.ReplacedAt is not null);
        Assert.Equal((VerdictKind.Pressures, Actor.Agent), (replaced.Kind, replaced.By));
        var verdicts = (await Calls.HistoryAsync(client, ticker)).Where(entry => entry.Action == ActionName.AssignVerdict).ToArray();
        Assert.Equal([Actor.Owner, Actor.Agent], verdicts.Select(entry => entry.Actor).ToArray());
    }

    [Fact]
    public async Task The_reading_list_puts_what_changes_the_thesis_first_and_shows_a_proposal_with_the_thread_it_came_from()
    {
        var (client, ticker, assumption) = await FollowedAsync();
        var pressured = await EventAsync(client, ticker, "Pozew");
        await VerdictAsync(client, pressured, "pressures", assumption);
        await OpenAsync(client, pressured, assumption, "Pozew");
        var outside = await EventAsync(client, ticker, "Konkurent");
        await VerdictAsync(client, outside, "outside-thesis");
        await OpenAsync(client, outside, null, "Konkurent", Calls.Assumption("Policja zostaje"));
        var supporting = await EventAsync(client, ticker, "Kontrakt");
        await VerdictAsync(client, supporting, "supports", assumption);
        await OpenAsync(client, supporting, assumption, "Kontrakt");

        var entries = await ListOf(client, ticker);

        Assert.Equal(["Konkurent", "Pozew", "Kontrakt"], entries.Select(entry => entry.Thread?.Title).ToArray());
        Assert.Equal("Policja zostaje", Assert.Single(entries[0].Proposal?.Edit.Assumptions ?? []).Claim);
        Assert.DoesNotContain(entries, entry => entry.Kind == ReadingEntryKind.Proposal);
    }

    [Fact]
    public async Task A_thread_outside_the_thesis_keeps_one_proposal_which_a_later_event_rewords()
    {
        var (client, ticker, _) = await FollowedAsync();
        var first = await EventAsync(client, ticker, "Konkurent");
        await VerdictAsync(client, first, "outside-thesis");
        var thread = await ThreadOf(await OpenAsync(client, first, null, "Konkurent", Calls.Assumption("Policja zostaje")), client, ticker);
        var second = await EventAsync(client, ticker, "Konkurent obniża ceny");
        await VerdictAsync(client, second, "outside-thesis");
        var extended = await ExtendAsync(client, thread, second, "Konkurent obniżył ceny.", Calls.Assumption("Marża się utrzymuje"));

        Assert.True(extended.IsSuccessStatusCode, await extended.Content.ReadAsStringAsync(Cancellation));
        var entry = Assert.Single(await ListOf(client, ticker));
        var proposed = Assert.Single(entry.Proposal?.Edit.Assumptions ?? []);
        Assert.Equal("Marża się utrzymuje", proposed.Claim);
        Assert.Equal([first, second], proposed.Events.Order());
        Assert.Equal([second, first], [.. entry.Thread?.Fresh.Select(one => one.Event) ?? []]);
        var thesis = await client.GetFromJsonAsync<CompanyThesis>($"/api/companies/{ticker}/thesis", Cancellation);
        Assert.Single(thesis?.Proposals ?? []);
    }

    [Fact]
    public async Task A_read_thread_shows_only_what_is_new_and_folds_the_rest_behind_its_first_event()
    {
        var (client, ticker, assumption) = await FollowedAsync();
        var first = await EventAsync(client, ticker, "Pozew");
        await VerdictAsync(client, first, "pressures", assumption);
        var thread = await ThreadOf(await OpenAsync(client, first, assumption), client, ticker);
        var second = await EventAsync(client, ticker, "Rozprawa");
        await VerdictAsync(client, second, "pressures", assumption);
        await ExtendAsync(client, thread, second, "Ruszyła rozprawa.");
        await MarkAsync(client, "mark-as-read", "thread", thread);
        var third = await EventAsync(client, ticker, "Ugoda");
        await VerdictAsync(client, third, "supports", assumption);
        await ExtendAsync(client, thread, third, "Strony zawarły ugodę.");

        var shown = Assert.Single(await ListOf(client, ticker)).Thread;

        Assert.Equal([third], [.. shown?.Fresh.Select(one => one.Event) ?? []]);
        Assert.Equal((2, first), (shown?.Earlier, shown?.Opening?.Event));
    }
}
