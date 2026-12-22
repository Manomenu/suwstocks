using System.Net;
using Suwstocks.Ontology.Knowledge;

namespace Suwstocks.Server.Tests.Knowledge;

public sealed class EventTests(TestDatabase database, ClassServer server) : IClassFixture<ClassServer>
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

    private static Task<HttpResponseMessage> EventAsync(HttpClient client, string ticker, string title, object source) =>
        Calls.RunAsync(
            client,
            "record-event",
            new
            {
                company = ticker,
                kind = "legal",
                title,
                occurredOn = "2025-10-01",
                source,
            },
            "agent"
        );

    private static async Task<long> RecordAsync(HttpClient client, string ticker, object source, string title = "Pozew o rynek kamer") =>
        (await Facts.EntryOf(await EventAsync(client, ticker, title, source))).Subject?.Id ?? 0;

    [Fact]
    public async Task An_event_without_a_source_is_refused()
    {
        var (client, ticker) = await CompanyAsync();

        var response = await Calls.RunAsync(
            client,
            "record-event",
            new
            {
                company = ticker,
                kind = "legal",
                title = "Pozew",
                occurredOn = "2025-10-01",
            },
            "agent"
        );

        Assert.Equal("source-missing", await Calls.RefusalOf(response));
        Assert.Empty(await Facts.EventsAsync(client, ticker));
    }

    [Fact]
    public async Task A_second_report_of_an_event_joins_it_and_a_primary_one_adds_its_source()
    {
        var (client, ticker) = await CompanyAsync();
        var press = Facts.Press();

        var first = await RecordAsync(client, ticker, press);
        var again = await RecordAsync(client, ticker, press);
        var pressOnly = Assert.Single(await Facts.EventsAsync(client, ticker));
        await Calls.RunAsync(
            client,
            "record-event",
            new
            {
                company = ticker,
                @event = first,
                source = Facts.Source("court", "ruling"),
            },
            "agent"
        );
        var joined = Assert.Single(await Facts.EventsAsync(client, ticker));

        Assert.Equal(first, again);
        Assert.Equal([SourceKind.Press], pressOnly.Sources.Select(source => source.Kind));
        Assert.Equal([SourceKind.Press, SourceKind.Court], joined.Sources.Select(source => source.Kind));
    }

    [Fact]
    public async Task Two_events_cited_from_one_filing_stay_two()
    {
        var (client, ticker) = await CompanyAsync();
        var filing = Facts.Filing();

        var lawsuit = await RecordAsync(client, ticker, filing, "Pozew o kamery");
        var response = await Calls.RunAsync(
            client,
            "record-event",
            new
            {
                company = ticker,
                kind = "acquisition",
                title = "Przejęcie Fusus",
                occurredOn = "2025-10-01",
                source = filing,
            },
            "agent"
        );
        var acquisition = (await Facts.EntryOf(response)).Subject?.Id;

        Assert.NotEqual(lawsuit, acquisition);
        Assert.Equal(
            ["Pozew o kamery", "Przejęcie Fusus"],
            (await Facts.EventsAsync(client, ticker)).Select(@event => @event.Title).Order()
        );
    }

    [Fact]
    public async Task A_split_without_the_kind_of_the_new_event_is_refused()
    {
        var (client, ticker) = await CompanyAsync();
        var kept = await RecordAsync(client, ticker, Facts.Press("one"), "Pozew");
        var merged = await RecordAsync(client, ticker, Facts.Press("two"), "Pozew zbiorowy");
        await Calls.RunAsync(client, "merge-events", new { @event = kept, merged });
        var moving = Assert.Single(await Facts.EventsAsync(client, ticker)).Sources.Single(source => source.Title == "two").Id;

        var response = await Calls.RunAsync(
            client,
            "split-event",
            new
            {
                @event = kept,
                sources = new[] { moving },
                title = "Dochodzenie",
                occurredOn = "2025-11-02",
            }
        );

        Assert.Equal("event-incomplete", await Calls.RefusalOf(response));
        Assert.Single(await Facts.EventsAsync(client, ticker));
    }

    [Fact]
    public async Task A_new_event_needs_its_kind_title_and_day()
    {
        var (client, ticker) = await CompanyAsync();

        var response = await Calls.RunAsync(client, "record-event", new { company = ticker, source = Facts.Press() }, "agent");

        Assert.Equal("event-incomplete", await Calls.RefusalOf(response));
    }

    [Fact]
    public async Task Merging_moves_the_sources_and_splitting_moves_them_back()
    {
        var (client, ticker) = await CompanyAsync();
        var kept = await RecordAsync(client, ticker, Facts.Press("one"), "Pozew");
        var merged = await RecordAsync(client, ticker, Facts.Press("two"), "Pozew zbiorowy");

        await Calls.RunAsync(client, "merge-events", new { @event = kept, merged });
        var one = Assert.Single(await Facts.EventsAsync(client, ticker));
        var moving = one.Sources.Single(source => source.Title == "two").Id;
        await Calls.RunAsync(
            client,
            "split-event",
            new
            {
                @event = kept,
                sources = new[] { moving },
                kind = "regulatory",
                title = "Dochodzenie",
                occurredOn = "2025-11-02",
            }
        );
        var two = await Facts.EventsAsync(client, ticker);

        Assert.Equal(2, one.Sources.Count);
        Assert.Equal([("Dochodzenie", "two"), ("Pozew", "one")], two.Select(@event => (@event.Title, Assert.Single(@event.Sources).Title)));
    }

    [Fact]
    public async Task Events_as_of_a_moment_leave_out_what_was_recorded_merged_or_split_later()
    {
        var (client, ticker) = await CompanyAsync();
        var recorded = await Facts.EntryOf(await EventAsync(client, ticker, "Pozew", Facts.Press("one")));
        var other = await Facts.EntryOf(await EventAsync(client, ticker, "Pozew zbiorowy", Facts.Press("two")));
        var kept = recorded.Subject?.Id;
        var joined = await Facts.EntryOf(
            await Calls.RunAsync(
                client,
                "record-event",
                new
                {
                    company = ticker,
                    @event = kept,
                    source = Facts.Press("three"),
                },
                "agent"
            )
        );
        var merged = await Facts.EntryOf(await Calls.RunAsync(client, "merge-events", new { @event = kept, merged = other.Subject?.Id }));
        var moving = Assert.Single(await Facts.EventsAsync(client, ticker)).Sources.Single(source => source.Title == "two").Id;
        await Calls.RunAsync(
            client,
            "split-event",
            new
            {
                @event = kept,
                sources = new[] { moving },
                kind = "regulatory",
                title = "Dochodzenie",
                occurredOn = "2025-11-02",
            }
        );

        async Task<IEnumerable<(string, string)>> AsOfAsync(DateTimeOffset? moment)
        {
            return (await Facts.EventsAsync(client, ticker, moment))
                .Select(@event => (@event.Title, string.Join(",", @event.Sources.Select(source => source.Title).Order())))
                .Order();
        }

        Assert.Empty(await AsOfAsync(recorded.At.AddTicks(-10)));
        Assert.Equal([("Pozew", "one")], await AsOfAsync(recorded.At));
        Assert.Equal([("Pozew", "one"), ("Pozew zbiorowy", "two")], await AsOfAsync(other.At));
        Assert.Equal([("Pozew", "one,three"), ("Pozew zbiorowy", "two")], await AsOfAsync(joined.At));
        Assert.Equal([("Pozew", "one,three,two")], await AsOfAsync(merged.At));
        Assert.Equal([("Dochodzenie", "two"), ("Pozew", "one,three")], await AsOfAsync(null));
        Assert.Null(
            Assert.Single(await Facts.EveryEventAsync(client, ticker, joined.At), @event => @event.Title == "Pozew zbiorowy").MergedAt
        );
        Assert.Equal(
            merged.At,
            Assert.Single(await Facts.EveryEventAsync(client, ticker), @event => @event.Title == "Pozew zbiorowy").MergedAt
        );
    }

    [Fact]
    public async Task Splitting_off_every_source_or_one_the_event_lacks_is_refused()
    {
        var (client, ticker) = await CompanyAsync();
        var only = await RecordAsync(client, ticker, Facts.Press());
        var source = Assert.Single(Assert.Single(await Facts.EventsAsync(client, ticker)).Sources).Id;

        async Task<string?> SplitAsync(long[] sources)
        {
            return await Calls.RefusalOf(
                await Calls.RunAsync(
                    client,
                    "split-event",
                    new
                    {
                        @event = only,
                        sources,
                        kind = "legal",
                        title = "Inne",
                        occurredOn = "2025-10-01",
                    }
                )
            );
        }

        Assert.Equal("split-invalid", await SplitAsync([source]));
        Assert.Equal("split-invalid", await SplitAsync([source + 1_000_000]));
        Assert.Equal("split-invalid", await SplitAsync([]));
    }

    [Fact]
    public async Task Events_of_two_companies_or_one_event_twice_cannot_be_merged()
    {
        var (client, ticker) = await CompanyAsync();
        var other = Calls.FreshTicker();
        await Calls.AddAsync(client, other);
        var mine = await RecordAsync(client, ticker, Facts.Press());
        var theirs = await RecordAsync(client, other, Facts.Press());

        var across = await Calls.RunAsync(client, "merge-events", new { @event = mine, merged = theirs });
        var itself = await Calls.RunAsync(client, "merge-events", new { @event = mine, merged = mine });

        Assert.Equal("merge-invalid", await Calls.RefusalOf(across));
        Assert.Equal("merge-invalid", await Calls.RefusalOf(itself));
    }

    private static Task<HttpResponseMessage> MoveAsync(HttpClient client, string ticker, string kind, long? cause) =>
        Calls.RunAsync(
            client,
            "record-event",
            new
            {
                company = ticker,
                kind,
                title = "Kurs -9,0% w jeden dzień",
                occurredOn = "2025-10-02",
                source = Facts.Source("prices", "Tiingo"),
                cause,
            },
            "agent"
        );

    [Fact]
    public async Task A_price_move_names_the_event_that_explains_it_and_only_a_price_move_of_the_same_company_names_a_cause()
    {
        var (client, ticker) = await CompanyAsync();
        var (other, otherTicker) = await CompanyAsync();
        var lawsuit = await RecordAsync(client, ticker, Facts.Filing());
        var foreign = await RecordAsync(other, otherTicker, Facts.Filing("8-K"));

        var explained = await MoveAsync(client, ticker, "price-move", lawsuit);
        var notAMove = await MoveAsync(client, ticker, "legal", lawsuit);
        var foreignCause = await MoveAsync(client, ticker, "price-move", foreign);
        var unexplained = await MoveAsync(client, ticker, "price-move", null);

        Assert.Equal(HttpStatusCode.OK, explained.StatusCode);
        Assert.Equal("cause-invalid", await Calls.RefusalOf(notAMove));
        Assert.Equal("cause-invalid", await Calls.RefusalOf(foreignCause));
        Assert.Equal(HttpStatusCode.OK, unexplained.StatusCode);
        var moves = (await Facts.EventsAsync(client, ticker)).Where(@event => @event.Kind == EventKind.PriceMove).ToList();
        Assert.Equal([null, lawsuit], moves.Select(move => move.Cause).Order());
    }

    [Fact]
    public async Task A_price_move_names_its_cause_as_it_stood_at_the_moment_asked_for_and_the_event_it_was_merged_into_after()
    {
        var (client, ticker) = await CompanyAsync();
        var lawsuit = await RecordAsync(client, ticker, Facts.Filing());
        var move = await Facts.EntryOf(await MoveAsync(client, ticker, "price-move", lawsuit));
        var kept = await RecordAsync(client, ticker, Facts.Press("later"), "Pozew zbiorowy");
        await Calls.RunAsync(client, "merge-events", new { @event = kept, merged = lawsuit });

        async Task<long?> CauseAsync(DateTimeOffset? moment)
        {
            return (await Facts.EventsAsync(client, ticker, moment)).Single(@event => @event.Kind == EventKind.PriceMove).Cause;
        }

        Assert.Equal(lawsuit, await CauseAsync(move.At));
        Assert.Equal(kept, await CauseAsync(null));
    }
}
