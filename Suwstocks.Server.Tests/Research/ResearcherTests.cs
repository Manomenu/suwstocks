using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using ModelContextProtocol.Protocol;
using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Companies;
using Suwstocks.Ontology.Knowledge;
using Suwstocks.Ontology.Thesis;
using Suwstocks.Ontology.Threads;
using Suwstocks.Server.Research;
using Suwstocks.Server.Tests.Knowledge;
using Suwstocks.Twins.Api;
using Suwstocks.Twins.Finnhub;
using Suwstocks.Twins.OpenRouter;
using Suwstocks.Twins.Tiingo;

namespace Suwstocks.Server.Tests.Research;

[Collection(typeof(ResearchRunsAlone))]
public sealed class ResearcherTests(TestDatabase database, ClassServer server) : IClassFixture<ClassServer>
{
    private const string Halvard = "HLVD";
    private const string Quarant = "QRNT";
    private const string AnnualReport = "0009000001-26-000002";

    private static readonly string[] SharesConcept = ["dei:EntityCommonStockSharesOutstanding"];

    private TestApp App => server.App;

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static WebApplicationFactory<Program> With(TestApp app, Dictionary<string, string?> settings) =>
        app.WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(settings))
        );

    private static string Arguments(object value) => JsonSerializer.Serialize(value, JsonSerializerOptions.Web);

    private static object Filing(string document = "hlvd-20251231.htm") =>
        new
        {
            url = $"https://www.sec.gov/Archives/edgar/data/9000001/000900000126000002/{document}",
            kind = "filing",
            title = "10-K za 2025",
            publishedOn = "2026-02-24",
            evidence = new { kind = "explanation", words = "Shares outstanding on the cover page of the annual report." },
        };

    private static ScriptedCall Shares(object? source) =>
        new(
            "record_observation",
            Arguments(
                new
                {
                    indicator = "shares-outstanding",
                    period = "2025",
                    value = new { number = 41_250_000 },
                    source,
                }
            )
        );

    private static ScriptedCall Finish(string summary = "Zapisano liczbę akcji.") =>
        new(
            "finish",
            Arguments(
                new
                {
                    summary,
                    notFound = RequiredFacts
                        .All.Select(KebabCase.Of)
                        .Concat(
                            HalvardEngines.SelectMany(engine =>
                                new[] { $"revenue-engine-payer of {engine}", $"revenue-engine-offering of {engine}" }
                            )
                        ),
                }
            )
        );

    private static readonly string[] HalvardEngines =
    [
        "Calibration and software subscriptions",
        "Oprogramowanie kalibracyjne",
        "Platforma",
    ];

    private static ScriptedCall FinishAnswering(string summary, int found = 0, string foundAnswer = "Znaleziono pozew.") =>
        new(
            "finish",
            Arguments(
                new
                {
                    summary,
                    answers = Enumerable
                        .Range(1, 30)
                        .Select(question => new
                        {
                            question,
                            found = question == found,
                            answer = question == found ? foundAnswer : "Nic nowego.",
                        }),
                    ownQuestions = new[]
                    {
                        new
                        {
                            question = "Czy spółka zmieniła biegłego rewidenta?",
                            found = false,
                            answer = "Nie.",
                        },
                    },
                }
            )
        );

    private async Task<HttpClient> CompanyAsync(WebApplicationFactory<Program> app, string ticker)
    {
        database.SkipWhenUnavailable();
        var client = app.CreateClient();
        await Calls.AddAsync(client, ticker);
        return client;
    }

    private static Task<CallToolResult> ResearchAsync(WebApplicationFactory<Program> app, string ticker) =>
        Calls.OwnerAsksClaudeAsync(app, ActionName.ResearchCompany, new { ticker });

    private static async Task<ResearchRun?> RunOfAsync(HttpClient client, string ticker) =>
        (await client.GetFromJsonAsync<ResearchRun[]>("/api/research/", Cancellation) ?? []).SingleOrDefault(run => run.Ticker == ticker);

    private static async Task<ResearchRun> EndedAsync(HttpClient client, string ticker)
    {
        for (var attempt = 0; attempt < 200; attempt++)
        {
            if (await RunOfAsync(client, ticker) is { State: not ResearchRunning } run)
            {
                return run;
            }
            await Task.Delay(TimeSpan.FromMilliseconds(50), Cancellation);
        }
        throw new TimeoutException($"The research of {ticker} did not end within 10 seconds.");
    }

    private async Task<ResearchRun> ResearchedAsync(WebApplicationFactory<Program> app, string ticker, params ModelTurn[] script)
    {
        database.SkipWhenUnavailable();
        using var client = app.CreateClient();
        await QuietAsync(client, ticker);
        App.Twin.OpenRouter.Script(script);
        if ((await client.GetAsync($"/api/companies/{ticker}", Cancellation)).StatusCode == HttpStatusCode.NotFound)
        {
            Assert.True((await Calls.AddAsync(client, ticker)).IsSuccessStatusCode);
        }
        else
        {
            Assert.NotEqual(true, (await ResearchAsync(app, ticker)).IsError);
        }
        return await EndedAsync(client, ticker);
    }

    private static string Day(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static async Task QuietAsync(HttpClient client, string ticker)
    {
        if (await RunOfAsync(client, ticker) is not null)
        {
            await EndedAsync(client, ticker);
        }
    }

    private static string ToolMessage(ReceivedCompletion request, int index = -1)
    {
        var tools = request.Messages.Where(message => message.GetProperty("role").GetString() == "tool").ToList();
        return tools[index < 0 ? tools.Count + index : index].GetProperty("content").GetString() ?? "";
    }

    [Fact]
    public async Task Each_tool_call_of_the_model_reaches_the_sec_or_an_action_run_by_the_agent_and_a_refusal_goes_back_to_the_model()
    {
        await ResearchedAsync(App, Halvard);
        var before = App.Twin.OpenRouter.Received.Count;

        var run = await ResearchedAsync(
            App,
            Halvard,
            ModelTurn.CallsTool("list_filings", "{}"),
            ModelTurn.CallsTool("read_filing", Arguments(new { accessionNumber = AnnualReport })),
            ModelTurn.CallsTool("read_company_facts", Arguments(new { concepts = SharesConcept })),
            ModelTurn.CallsTools(Shares(source: null)),
            ModelTurn.CallsTools(Shares(Filing())),
            ModelTurn.CallsTools(Finish())
        );
        var requests = App.Twin.OpenRouter.Received.Skip(before).ToList();
        using var client = App.CreateClient();
        var history = await Calls.HistoryAsync(client, Halvard);
        var shares = (await Facts.KnowledgeAsync(client, Halvard)).Capital.Single(slot =>
            slot.Indicator == Indicator.SharesOutstanding && slot.Period == "2025"
        );

        Assert.Equal((true, 1, 0, 1), (run.Finished(), run.Facts, run.Events, run.Documents));
        Assert.Contains(run.StartedBy, new[] { Actor.OwnerViaAgent, Actor.OwnerViaClaude });
        Assert.Equal(6, requests.Count);
        Assert.Equal(
            [
                "list_filings",
                "read_filing",
                "read_company_facts",
                "read_transcript",
                "read_consensus",
                "read_document",
                "read_knowledge",
                "read_relations",
                "web_search",
                "search_knowledge",
                "record_observation",
                "record_promise",
                "record_event",
                "note_not_found",
                "finish",
            ],
            requests[0].ToolNames
        );
        Assert.Contains("0009000001-26-000002", ToolMessage(requests[1]), StringComparison.Ordinal);
        Assert.Contains("hlvd-20251231.htm", ToolMessage(requests[1]), StringComparison.Ordinal);
        Assert.Contains("41,250,000 shares", ToolMessage(requests[2]), StringComparison.Ordinal);
        Assert.DoesNotContain("<", ToolMessage(requests[2]), StringComparison.Ordinal);
        Assert.Contains("41250000", ToolMessage(requests[3]), StringComparison.Ordinal);
        Assert.Contains("source-missing", ToolMessage(requests[4]), StringComparison.Ordinal);
        Assert.StartsWith("Done: observation ", ToolMessage(requests[5]), StringComparison.Ordinal);
        Assert.Equal(41_250_000m, Assert.IsType<NumberValue>(Assert.Single(shares.Observations).Value).Number);
        Assert.Equal(
            [ActionName.FinishResearch, ActionName.RecordObservation, ActionName.ResearchCompany],
            history.Take(3).Select(entry => entry.Action)
        );
        Assert.Equal([Actor.Agent, Actor.Agent, run.StartedBy], history.Take(3).Select(entry => entry.Actor));
        Assert.Equal("Zapisano liczbę akcji.", history[0].Reason);
    }

    private Uri Statement(int number, string quarter = "2026Q3") =>
        new(App.Twin.AlphaVantageBaseAddress, $"query?function=EARNINGS_CALL_TRANSCRIPT&symbol=HLVD&quarter={quarter}#statement-{number}");

    private ScriptedCall Offering(int statement, string text, string kind = "transcript", string quarter = "2026Q3") =>
        new(
            "record_observation",
            Arguments(
                new
                {
                    indicator = "revenue-engine-offering",
                    subject = new { name = "Oprogramowanie kalibracyjne" },
                    value = new { text },
                    source = new
                    {
                        url = Statement(statement, quarter),
                        kind,
                        title = "Rozmowa wynikowa 2026Q3",
                        publishedOn = "2026-10-29",
                        evidence = new
                        {
                            kind = "quote",
                            words = quarter == "2026Q2" ? "Demand from utilities stayed strong" : "we raised prices by six percent",
                        },
                    },
                }
            )
        );

    private static ScriptedCall ConsensusPromise(Uri copy, DateOnly readOn, decimal high, string marker) =>
        new(
            "record_promise",
            Arguments(
                new
                {
                    author = new { kind = "analysts", name = "Analysts' consensus" },
                    words = $"Revenue of 461.8 million dollars in 2026, from 9 analysts {marker}",
                    target = new
                    {
                        indicator = "revenue",
                        period = "2026",
                        low = 455_200_000m,
                        high,
                    },
                    deadline = "2026-12-31",
                    source = new
                    {
                        url = copy.AbsoluteUri,
                        kind = "consensus",
                        title = $"Analysts' consensus of {Day(readOn)}",
                        publishedOn = Day(readOn),
                        evidence = new
                        {
                            kind = "explanation",
                            words = "Fiscal year 2026: revenue average 461.8 million, from 455.2 to 470.1 million, 9 analysts.",
                        },
                    },
                }
            )
        );

    [Fact]
    public async Task The_consensus_is_fetched_once_a_day_kept_without_the_key_and_an_analysts_promise_holds_only_its_numbers()
    {
        await ResearchedAsync(App, Halvard);
        var before = App.Twin.OpenRouter.Received.Count;
        var asked = App.Twin.AlphaVantage.Asked.Count;
        var marker = Guid.NewGuid().ToString("N")[..8];
        var readOn = DateOnly.FromDateTime(App.Services.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime);
        var copy = new Uri(
            $"{App.Services.GetRequiredService<AlphaVantageClient>().ConsensusAddress(Halvard).AbsoluteUri}#read-{Day(readOn)}"
        );

        var run = await ResearchedAsync(
            App,
            Halvard,
            ModelTurn.CallsTool("read_consensus", Arguments(new { })),
            ModelTurn.CallsTool("read_consensus", Arguments(new { })),
            ModelTurn.CallsTools(ConsensusPromise(copy, readOn, 480_000_000m, marker)),
            ModelTurn.CallsTools(ConsensusPromise(copy, readOn, 470_100_000m, marker)),
            ModelTurn.CallsTools(Finish())
        );
        var requests = App.Twin.OpenRouter.Received.Skip(before).ToList();
        using var client = App.CreateClient();
        var promise = (await Facts.KnowledgeAsync(client, Halvard)).Promises.Single(promise =>
            promise.Words.Contains(marker, StringComparison.Ordinal)
        );
        var source = Assert.Single(promise.Sources);

        Assert.True(run.Finished());
        Assert.Single(App.Twin.AlphaVantage.Asked.Skip(asked), call => call is { Symbol: Halvard, Quarter: null });
        Assert.Contains(copy.AbsoluteUri, ToolMessage(requests[1]), StringComparison.Ordinal);
        Assert.Contains("470100000", ToolMessage(requests[1]), StringComparison.Ordinal);
        Assert.Equal(ToolMessage(requests[1]), ToolMessage(requests[2]));
        Assert.Contains("consensus-not-in-copy", ToolMessage(requests[3]), StringComparison.Ordinal);
        Assert.Equal(
            (PromiseAuthorKind.Analysts, 455_200_000m, 470_100_000m),
            (promise.Author.Kind, promise.Target.Low, promise.Target.High)
        );
        Assert.Equal((SourceKind.Consensus, new ConsensusCopy(Halvard, readOn)), (source.Kind, source.Consensus));
        Assert.DoesNotContain("apikey", source.Url.AbsoluteUri, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task A_call_transcript_is_fetched_once_kept_in_the_app_and_a_fact_cites_one_of_its_statements_without_the_key()
    {
        await ResearchedAsync(App, Halvard);
        var before = App.Twin.OpenRouter.Received.Count;
        var asked = App.Twin.AlphaVantage.Asked.Count;
        var marker = Guid.NewGuid().ToString("N")[..8];

        var run = await ResearchedAsync(
            App,
            Halvard,
            ModelTurn.CallsTool("read_transcript", Arguments(new { quarter = "2026Q3" })),
            ModelTurn.CallsTool("read_transcript", Arguments(new { quarter = " 2026q3 " })),
            ModelTurn.CallsTools(Offering(99, $"Wymyślona wypowiedź {marker}")),
            ModelTurn.CallsTools(Offering(2, $"Oprogramowanie kalibracyjne dla zakładów energetycznych {marker}")),
            ModelTurn.CallsTools(Finish())
        );
        var requests = App.Twin.OpenRouter.Received.Skip(before).ToList();
        using var client = App.CreateClient();
        var offering = (await Facts.KnowledgeAsync(client, Halvard))
            .RevenueEngines.SelectMany(engine => engine.Slots)
            .Where(slot => slot.Indicator == Indicator.RevenueEngineOffering)
            .SelectMany(slot => slot.Observations)
            .Single(observation => observation.Value is TextValue { Text: var text } && text.Contains(marker, StringComparison.Ordinal));
        var source = Assert.Single(offering.Sources);

        Assert.True(run.Finished());
        Assert.Single(App.Twin.AlphaVantage.Asked.Skip(asked), call => call is { Symbol: Halvard, Quarter: "2026Q3" });
        Assert.Contains("Ingrid Halvard", ToolMessage(requests[1]), StringComparison.Ordinal);
        Assert.Contains("#statement-2", ToolMessage(requests[1]), StringComparison.Ordinal);
        Assert.Equal(ToolMessage(requests[1]), ToolMessage(requests[2]));
        Assert.Contains("statement-unknown", ToolMessage(requests[3]), StringComparison.Ordinal);
        Assert.Equal(SourceKind.Transcript, source.Kind);
        Assert.Equal(new Statement(Halvard, "2026Q3", 2, "Ingrid Halvard", "CEO", source.Statement?.Words ?? ""), source.Statement);
        Assert.Contains("without losing a single utility customer", source.Statement?.Words, StringComparison.Ordinal);
        Assert.DoesNotContain("apikey", source.Url.AbsoluteUri, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("test-alphavantage-key", source.Url.AbsoluteUri, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_statement_url_first_cited_as_another_kind_shows_its_statement_once_a_fact_cites_it_as_a_transcript()
    {
        await ResearchedAsync(App, Halvard);
        var marker = Guid.NewGuid().ToString("N")[..8];

        var run = await ResearchedAsync(
            App,
            Halvard,
            ModelTurn.CallsTool("read_transcript", Arguments(new { quarter = "2026Q2" })),
            ModelTurn.CallsTools(Offering(2, $"Najpierw jako inne źródło {marker}", "other", "2026Q2")),
            ModelTurn.CallsTools(Offering(2, $"Potem jako transkrypt {marker}", quarter: "2026Q2")),
            ModelTurn.CallsTools(Finish())
        );
        using var client = App.CreateClient();
        var sources = (await Facts.KnowledgeAsync(client, Halvard))
            .RevenueEngines.SelectMany(engine => engine.Slots)
            .SelectMany(slot => slot.Observations)
            .Where(observation => observation.Value is TextValue { Text: var text } && text.Contains(marker, StringComparison.Ordinal))
            .SelectMany(observation => observation.Sources)
            .ToList();

        Assert.True(run.Finished());
        Assert.Equal(2, sources.Count);
        Assert.All(sources, source => Assert.Equal((SourceKind.Transcript, 2), (source.Kind, source.Statement?.Number)));
    }

    [Fact]
    public async Task Without_an_alpha_vantage_key_the_researcher_is_told_transcripts_are_not_available_and_the_research_still_finishes()
    {
        await using var noKey = With(App, new() { ["AlphaVantage:ApiKey"] = "" });
        await ResearchedAsync(App, Halvard);
        var before = App.Twin.OpenRouter.Received.Count;
        var asked = App.Twin.AlphaVantage.Asked.Count;

        var run = await ResearchedAsync(
            noKey,
            Halvard,
            ModelTurn.CallsTool("read_transcript", Arguments(new { quarter = "2025Q4" })),
            ModelTurn.CallsTools(Finish())
        );
        var requests = App.Twin.OpenRouter.Received.Skip(before).ToList();

        Assert.True(run.Finished());
        Assert.Equal(asked, App.Twin.AlphaVantage.Asked.Count);
        Assert.Equal("Call transcripts are not available in this app: work from the filings.", ToolMessage(requests[1]));
    }

    [Fact]
    public async Task With_nothing_scripted_the_twin_researches_halvard_and_its_facts_and_event_arrive_with_their_sources()
    {
        var run = await ResearchedAsync(App, Halvard);
        using var client = App.CreateClient();
        var known = await Facts.KnowledgeAsync(client, Halvard);
        var events = await Facts.EventsAsync(client, Halvard);

        Assert.Equal((true, 3, 1, 2), (run.Finished(), run.Facts, run.Events, run.Documents));
        var debt = known.Capital.Single(slot => slot.Indicator == Indicator.NetDebt && slot.Period == "2025");
        var source = Assert.Single(Assert.Single(debt.Observations).Sources);
        Assert.Equal(SourceKind.Filing, source.Kind);
        Assert.EndsWith("hlvd-20251231.htm", source.Url.AbsolutePath, StringComparison.Ordinal);
        Assert.Contains(events, happened => happened.Kind == EventKind.Capital && happened.OccurredOn == new DateOnly(2026, 11, 17));
    }

    [Fact]
    public async Task With_an_accepted_thesis_the_model_gets_the_assumptions_and_gives_its_events_verdicts_and_threads_as_the_agent()
    {
        database.SkipWhenUnavailable();
        using var client = App.CreateClient();
        await Calls.FollowAsync(client, Quarant);
        var thesis = await client.GetFromJsonAsync<CompanyThesis>($"/api/companies/{Quarant}/thesis", Cancellation);
        var assumption = Assert.Single(thesis?.Assumptions ?? []).Id;
        var recorded = await Calls.RunAsync(
            client,
            "record-event",
            new
            {
                company = Quarant,
                kind = "capital",
                title = "Emisja akcji",
                occurredOn = "2026-03-02",
                source = Filing("qrnt-8k.htm"),
            },
            "agent"
        );
        var @event = (await Facts.EntryOf(recorded)).Subject?.Id ?? 0;
        var before = App.Twin.OpenRouter.Received.Count;

        var run = await ResearchedAsync(
            App,
            Quarant,
            ModelTurn.CallsTools(
                new ScriptedCall(
                    "assign_verdict",
                    Arguments(
                        new
                        {
                            @event,
                            verdict = "pressures",
                            assumption,
                            reason = "Emisja rozwadnia.",
                        }
                    )
                ),
                new ScriptedCall(
                    "open_thread",
                    Arguments(
                        new
                        {
                            @event,
                            assumption,
                            title = "Emisja",
                            summary = "Spółka sprzedała nowe akcje.",
                        }
                    )
                )
            ),
            ModelTurn.CallsTools(FinishAnswering("Oceniono emisję."))
        );
        var request = App.Twin.OpenRouter.Received.Skip(before).First();
        var thread = Assert.Single(
            (await client.GetFromJsonAsync<CompanyThreads>($"/api/companies/{Quarant}/threads", Cancellation))?.Threads ?? []
        );

        Assert.IsType<ResearchFinished>(run.State);
        Assert.Contains("assign_verdict", request.ToolNames);
        Assert.Contains(request.Messages, message =>
            message.GetProperty("content").GetString()?.Contains($"assumption {assumption} ", StringComparison.Ordinal) == true
        );
        var entry = Assert.Single(thread.Timeline);
        Assert.Equal((@event, VerdictKind.Pressures, Actor.Agent), (entry.Event, entry.Verdict, entry.By));
    }

    [Fact]
    public async Task The_run_ends_finished_two_replies_after_what_is_left_covers_only_closing_and_a_read_is_cut_to_the_size_limit()
    {
        await using var limited = With(App, new() { ["Research:MaxCharactersPerRead"] = "1000" });
        await ResearchedAsync(limited, Halvard, ModelTurn.CallsTools(Shares(Filing())), ModelTurn.CallsTools(Finish()));
        var before = App.Twin.OpenRouter.Received.Count;

        var run = await ResearchedAsync(
            limited,
            Halvard,
            ModelTurn.CallsTool("read_filing", Arguments(new { accessionNumber = AnnualReport })) with
            {
                Cost = 0.01m,
            },
            ModelTurn.CallsTool("list_filings", "{}") with
            {
                Cost = 0.04m,
            },
            ModelTurn.CallsTool("list_filings", "{}") with
            {
                Cost = 0.001m,
            },
            ModelTurn.CallsTool("list_filings", "{}") with
            {
                Cost = 0.001m,
            }
        );
        var requests = App.Twin.OpenRouter.Received.Skip(before).ToList();

        Assert.True(run.Finished());
        Assert.Equal(4, requests.Count);
        Assert.Equal(ResearchPrompt.FinishOnly, ToolMessage(requests[3]));
        var read = ToolMessage(requests[1]);
        Assert.StartsWith("Characters 0 to 1000 of ", read, StringComparison.Ordinal);
        Assert.Contains("with offset 1000", read, StringComparison.Ordinal);
        Assert.InRange(read.Length, 1000, 1200);
    }

    private static ScriptedCall Engine(string indicator, object value, string? period = null) =>
        new(
            "record_observation",
            Arguments(
                new
                {
                    indicator,
                    subject = new { name = "Platforma" },
                    period,
                    value,
                    source = Filing(),
                }
            )
        );

    [Fact]
    public async Task A_wrong_value_is_refused_with_what_its_indicator_takes_and_tool_calls_written_as_text_do_not_finish_the_run()
    {
        var before = App.Twin.OpenRouter.Received.Count;

        var run = await ResearchedAsync(
            App,
            Halvard,
            ModelTurn.CallsTools(Engine("revenue-engine-payer", new { number = 12_000 })),
            ModelTurn.CallsTools(Engine("revenue-engine-growth", new { number = 1_600_000_000 }, "2025")),
            ModelTurn.Says("<｜DSML｜invoke name=\"record_observation\"><｜DSML｜parameter name=\"indicator\">net-debt"),
            ModelTurn.CallsTools(Shares(Filing())),
            ModelTurn.CallsTools(Finish())
        );
        var requests = App.Twin.OpenRouter.Received.Skip(before).ToList();
        var afterText = requests[3].Messages[^1];

        Assert.Equal((true, 1), (run.Finished(), run.Facts));
        Assert.Contains("value-invalid", ToolMessage(requests[1]), StringComparison.Ordinal);
        Assert.Contains("revenue-engine-payer takes text", ToolMessage(requests[1]), StringComparison.Ordinal);
        Assert.Contains("a percentage from -100 to 10000, never an amount", ToolMessage(requests[2]), StringComparison.Ordinal);
        Assert.Equal("user", afterText.GetProperty("role").GetString());
        Assert.Equal(ResearchPrompt.CallsAsText, afterText.GetProperty("content").GetString());
    }

    private static readonly string[] Acquisitions = ["acquisition-spending"];

    private static readonly string[] Leader = ["leader"];

    private static ScriptedCall ReadAt(int offset) => new("read_filing", Arguments(new { accessionNumber = AnnualReport, offset }));

    [Fact]
    public async Task A_fact_is_named_not_found_only_after_the_filing_that_would_state_it_was_read()
    {
        var before = App.Twin.OpenRouter.Received.Count;
        var noteLeader = new ScriptedCall("note_not_found", Arguments(new { indicators = Leader }));

        await ResearchedAsync(
            App,
            Halvard,
            ModelTurn.CallsTools(noteLeader) with
            {
                Cost = 0.001m,
            },
            ModelTurn.CallsTools(new ScriptedCall("list_filings", "{}"), noteLeader) with
            {
                Cost = 0.001m,
            },
            ModelTurn.CallsTools(ReadAt(0), noteLeader) with
            {
                Cost = 0.001m,
            }
        );
        var requests = App.Twin.OpenRouter.Received.Skip(before).ToList();

        Assert.Contains("call list_filings first", ToolMessage(requests[1]), StringComparison.Ordinal);
        Assert.Contains("read the company's DEF 14A or 10-K", ToolMessage(requests[2]), StringComparison.Ordinal);
        Assert.StartsWith("Noted as not found: leader", ToolMessage(requests[3]), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_first_research_reads_as_many_parts_as_it_chooses_before_recording_and_after_its_budget_only_records_and_finishes()
    {
        var before = App.Twin.OpenRouter.Received.Count;
        var noteAcquisitions = new ScriptedCall("note_not_found", Arguments(new { indicators = Acquisitions }));

        var run = await ResearchedAsync(
            App,
            Halvard,
            ModelTurn.CallsTools(ReadAt(0), ReadAt(10), ReadAt(20), ReadAt(30)) with
            {
                Cost = 0.005m,
            },
            ModelTurn.CallsTools(noteAcquisitions) with
            {
                Cost = 0.005m,
            },
            ModelTurn.CallsTools(ReadAt(30), ReadAt(40), ReadAt(50), noteAcquisitions, ReadAt(60), Shares(Filing())) with
            {
                Cost = 0.005m,
            },
            ModelTurn.CallsTools(ReadAt(0)) with
            {
                Cost = 0.02m,
            },
            ModelTurn.CallsTools(ReadAt(0)) with
            {
                Cost = 0.001m,
            },
            ModelTurn.CallsTools(Finish()) with
            {
                Cost = 0.001m,
            }
        );
        var requests = App.Twin.OpenRouter.Received.Skip(before).ToList();

        Assert.Equal((true, 1), (run.Finished(), run.Facts));
        Assert.StartsWith("Characters 20 to ", ToolMessage(requests[1], 2), StringComparison.Ordinal);
        Assert.StartsWith("Characters 30 to ", ToolMessage(requests[1], 3), StringComparison.Ordinal);
        Assert.StartsWith("Noted as not found: acquisition-spending", ToolMessage(requests[2]), StringComparison.Ordinal);
        Assert.StartsWith("Characters 30 to ", ToolMessage(requests[3], -6), StringComparison.Ordinal);
        Assert.StartsWith("Characters 60 to ", ToolMessage(requests[3], -2), StringComparison.Ordinal);
        Assert.Equal(6, requests.Count);
        Assert.Equal(
            ["record_observation", "record_event", "note_not_found", "finish"],
            new ReceivedCompletion(requests[4].Body).ToolNames
        );
        Assert.Equal(ResearchPrompt.FinishOnly, ToolMessage(requests[5]));
        Assert.All(requests.SkipLast(1), request => Assert.False(request.Body.TryGetProperty("tool_choice", out _)));
        Assert.Equal("finish", requests[^1].Body.GetProperty("tool_choice").GetProperty("function").GetProperty("name").GetString());
    }

    [Theory]
    [InlineData(400, ResearchFailure.ModelRejected)]
    [InlineData(402, ResearchFailure.ModelOutOfCredits)]
    [InlineData(429, ResearchFailure.ModelRateLimited)]
    [InlineData(503, ResearchFailure.ModelUnavailable)]
    public async Task A_failure_of_the_model_ends_the_run_failed_with_its_reason_and_keeps_what_it_recorded(
        int status,
        ResearchFailure expected
    )
    {
        var run = await ResearchedAsync(App, Halvard, ModelTurn.CallsTools(Shares(Filing())), ModelTurn.Fails(status, "scripted"));

        Assert.Equal((expected, 1, 1), (run.Failure(), run.Facts, run.Documents));
    }

    [Fact]
    public async Task A_refusal_of_the_model_ends_the_run_failed()
    {
        var run = await ResearchedAsync(App, Halvard, ModelTurn.Refuses("I cannot help with that."));

        Assert.Equal(ResearchFailure.ModelRefused, run.Failure());
    }

    [Fact]
    public async Task A_model_that_reports_a_cost_of_zero_ends_the_run_failed_since_the_budget_cannot_be_kept()
    {
        var before = App.Twin.OpenRouter.Received.Count;

        var run = await ResearchedAsync(App, Halvard, ModelTurn.CallsTool("list_filings", "{}") with { Cost = 0m });

        Assert.Equal(ResearchFailure.ModelUnavailable, run.Failure());
        Assert.Single(App.Twin.OpenRouter.Received.Skip(before));
    }

    [Fact]
    public async Task Without_a_model_key_or_a_declared_sec_caller_the_run_fails_as_not_configured()
    {
        await using var noKey = With(App, new() { ["OpenRouter:ApiKey"] = "" });
        await using var noCaller = With(App, new() { ["Sec:UserAgent"] = "" });

        var withoutKey = await ResearchedAsync(noKey, Halvard);
        var withoutCaller = await ResearchedAsync(noCaller, Halvard);

        Assert.Equal(ResearchFailure.ModelNotConfigured, withoutKey.Failure());
        Assert.Equal(ResearchFailure.SecNotConfigured, withoutCaller.Failure());
    }

    [Fact]
    public async Task A_company_the_sec_does_not_know_or_an_sec_that_refuses_ends_the_run_failed()
    {
        await using var throttled = RunningTwin.Start(new OpenRouterState(TestApp.OpenRouterKey, [TestApp.Model]));
        throttled.Sec.Throttle();
        await using var refusing = With(App, TestApp.PointedAt(throttled));
        using var known = await CompanyAsync(App, Halvard);

        var unknown = await ResearchedAsync(App, Calls.FreshTicker());
        var refused = await ResearchedAsync(refusing, Halvard);

        Assert.Equal(ResearchFailure.SecUnknownCompany, unknown.Failure());
        Assert.Equal(ResearchFailure.SecRefused, refused.Failure());
    }

    [Fact]
    public async Task A_second_request_while_the_company_is_researched_is_refused_and_a_company_not_in_the_ontology_cannot_be_researched()
    {
        const string Velmora = "VLMR";
        var client = await CompanyAsync(App, Velmora);
        await QuietAsync(client, Velmora);
        App.Twin.OpenRouter.Script(ModelTurn.CallsTools(Shares(Filing()), Finish("Gotowe.")) with { DelayMs = 1500 });

        var first = await ResearchAsync(App, Velmora);
        var second = await ResearchAsync(App, Velmora);
        var unknown = await ResearchAsync(App, Calls.FreshTicker());
        var run = await EndedAsync(client, Velmora);

        Assert.NotEqual(true, first.IsError);
        Assert.Contains("research-running", Calls.TextOf(second), StringComparison.Ordinal);
        Assert.Contains("company-unknown", Calls.TextOf(unknown), StringComparison.Ordinal);
        Assert.IsType<ResearchFinished>(run.State);
    }

    [Fact]
    public async Task A_run_left_going_by_a_stopped_server_ends_as_interrupted_when_the_server_starts()
    {
        var client = await CompanyAsync(App, Quarant);
        await QuietAsync(client, Quarant);
        var before = App.Twin.OpenRouter.Received.Count;
        App.Twin.OpenRouter.Script(
            ModelTurn.Says("Gotowe.") with
            {
                DelayMs = 1500,
                Company = Quarant,
            },
            ModelTurn.Fails((int)HttpStatusCode.ServiceUnavailable, "stopped") with
            {
                Company = Quarant,
            }
        );
        await ResearchAsync(App, Quarant);

        await using var restarted = With(App, []);
        using var restartedClient = restarted.CreateClient();
        var run = await RunOfAsync(restartedClient, Quarant);

        Assert.Equal(ResearchFailure.Interrupted, run?.Failure());
        await LeftRunStoppedAsync(before);
    }

    private async Task LeftRunStoppedAsync(int before)
    {
        for (var attempt = 0; attempt < 200; attempt++)
        {
            if (App.Twin.OpenRouter.Received.Count >= before + 2)
            {
                return;
            }
            await Task.Delay(TimeSpan.FromMilliseconds(50), Cancellation);
        }
        throw new TimeoutException("The run the stopped server left going did not make its last request within 10 seconds.");
    }

    [Fact]
    public async Task With_perplexity_chosen_the_web_search_call_goes_to_perplexity_and_not_to_parallel()
    {
        await using var perplexity = With(App, new() { ["Research:Search"] = "Perplexity" });
        var parallel = App.Twin.Parallel.Searches.Count;
        var searched = App.Twin.Perplexity.Searches.Count;

        var run = await ResearchedAsync(
            perplexity,
            Halvard,
            ModelTurn.CallsTools(WebSearch("halvard calibration market")),
            ModelTurn.CallsTools(Shares(Filing())),
            ModelTurn.CallsTools(Finish())
        );

        Assert.Equal(["halvard calibration market"], App.Twin.Perplexity.Searches.Skip(searched));
        Assert.Equal(parallel, App.Twin.Parallel.Searches.Count);
        Assert.Equal((true, 1), (run.Finished(), run.Searches));
    }

    [Fact]
    public async Task Each_web_search_call_runs_one_search_whose_cost_counts_and_none_runs_without_a_query_or_once_the_budget_is_kept_for_closing()
    {
        await using var tight = With(App, new() { ["Research:Budgets:OpenRouter:Recommended:First"] = "0.0015" });
        var before = App.Twin.OpenRouter.Received.Count;
        var searched = App.Twin.Parallel.Searches.Count;

        var run = await ResearchedAsync(
            tight,
            Halvard,
            ModelTurn.CallsTools(WebSearch("halvard calibration market"), WebSearch("halvard customers"), new("web_search", "")) with
            {
                Cost = 0.0004m,
            },
            ModelTurn.CallsTools(Shares(Filing())) with
            {
                Cost = 0.001m,
            },
            ModelTurn.CallsTools(Finish()) with
            {
                Cost = 0.001m,
            }
        );
        var requests = App.Twin.OpenRouter.Received.Skip(before).ToList();

        Assert.Equal(["halvard calibration market"], App.Twin.Parallel.Searches.Skip(searched));
        Assert.Equal((true, 1, 1), (run.Finished(), run.Searches, run.Facts));
        Assert.StartsWith("[{\"url\":\"https://search.example/", ToolMessage(requests[1], 0), StringComparison.Ordinal);
        Assert.Equal(ResearchPrompt.SearchOverBudget, ToolMessage(requests[1], 1));
        Assert.Equal(ResearchPrompt.NoQuery, ToolMessage(requests[1], 2));
        Assert.Equal([null, "budget-spent", "query-missing", null, null], await RefusalsAsync(tight, run.Id));
    }

    [Fact]
    public async Task A_company_that_is_not_a_recorded_competitor_and_an_address_no_tool_gave_are_refused()
    {
        var run = await ResearchedAsync(
            App,
            Halvard,
            ModelTurn.CallsTools(
                new("list_filings", Arguments(new { ticker = "ZZZQ" })),
                new("read_document", Arguments(new { url = "http://169.254.169.254/latest/meta-data/" }))
            ),
            ModelTurn.CallsTools(Shares(Filing())),
            ModelTurn.CallsTools(Finish())
        );

        Assert.Equal(["not-competitor", "address-unseen"], (await RefusalsAsync(App, run.Id)).Take(2));
    }

    private static async Task<string?[]> RefusalsAsync(WebApplicationFactory<Program> app, long run)
    {
        using var client = app.CreateClient();
        var sql = $"select refusal from work_log where run = {run} and step = 'tool-call' order by id";
        var lines = await client.GetFromJsonAsync<JsonElement[]>($"/api/work-log?sql={Uri.EscapeDataString(sql)}", Cancellation) ?? [];
        return [.. lines.Select(line => line.GetProperty("refusal").GetString())];
    }

    private static ScriptedCall WebSearch(string query) => new("web_search", Arguments(new { query }));

    private static readonly DateTimeOffset Now = new(2026, 11, 20, 12, 0, 0, TimeSpan.Zero);

    private static WebApplicationFactory<Program> OnTheDay(TestApp app) =>
        app.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
                services.AddSingleton<TimeProvider>(new FakeTimeProvider(Now) { AutoAdvanceAmount = SecPace.Gap })
            )
        );

    private static List<DateOnly> Weekdays(int count)
    {
        List<DateOnly> days = [];
        for (var day = DateOnly.FromDateTime(Now.UtcDateTime).AddDays(-1); days.Count < count; day = day.AddDays(-1))
        {
            if (day.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday))
            {
                days.Insert(0, day);
            }
        }
        return days;
    }

    private static DateOnly SeedDrop(TestApp app, string ticker, int sessionsAgo = 5)
    {
        var days = Weekdays(PriceMoves.Sessions + 80);
        var close = 100m;
        List<TwinClose> closes = [];
        foreach (var (day, index) in days.Select((day, index) => (day, index)))
        {
            close *=
                index == days.Count - sessionsAgo ? 0.9m
                : index % 2 == 0 ? 1.003m
                : 0.997m;
            closes.Add(new TwinClose(day, close));
        }
        app.Twin.Tiingo.Seed(new TwinPrices(ticker, closes));
        app.Twin.Tiingo.Seed(new TwinPrices("SPY", [.. days.Select(day => new TwinClose(day, 100m))]));
        return days[^sessionsAgo];
    }

    private static bool Asks(ReceivedCompletion request, DateOnly day) =>
        request.Messages.Any(message =>
            message.GetProperty("content").GetString()?.Contains($"\"day\":\"{day:yyyy-MM-dd}\"", StringComparison.Ordinal) == true
        );

    [Fact]
    public async Task The_first_research_after_the_first_thesis_starts_by_itself_and_looks_back_90_days_and_a_later_one_a_month()
    {
        database.SkipWhenUnavailable();
        const string ticker = "TRNW";
        var old = SeedDrop(App, ticker, sessionsAgo: 50);
        await using var onTheDay = OnTheDay(App);
        using var client = onTheDay.CreateClient();
        await Calls.AddAsync(client, ticker);
        var before = App.Twin.OpenRouter.Received.Count;

        await Calls.FollowAsync(client, ticker);
        var back = await Calls.ResearchEndedAsync(client, ticker);
        var lookingBack = App.Twin.OpenRouter.Received.Skip(before).First();
        var history = await Calls.HistoryAsync(client, ticker);
        var later = SeedDrop(App, ticker, sessionsAgo: 40);
        var monthly = App.Twin.OpenRouter.Received.Count;
        var again = await ResearchedAsync(onTheDay, ticker, ModelTurn.CallsTools(Finish("Nic.")));
        var aMonth = App.Twin.OpenRouter.Received.Skip(monthly).First();
        App.Twin.Tiingo.Forget();

        Assert.Equal(2, history.Count(entry => entry.Action == ActionName.ResearchCompany));
        Assert.Contains(history, entry => entry is { Action: ActionName.ResearchCompany, Actor: Actor.OwnerViaAgent });
        Assert.True(Asks(lookingBack, old));
        Assert.Contains("close_thread", lookingBack.ToolNames);
        Assert.IsType<ResearchFinished>(back.State);
        Assert.Equal(new LookedBack(90, 1, 0), back.LookedBack());
        Assert.False(Asks(aMonth, later));
        Assert.DoesNotContain("close_thread", aMonth.ToolNames);
        Assert.Null(Assert.IsType<ResearchFinished>(again.State).LookedBack);
    }

    [Fact]
    public async Task An_unusual_price_move_is_listed_for_the_model_the_run_fails_until_it_is_judged_and_once_judged_it_is_not_listed_again()
    {
        const string Merrow = "MRRW";
        database.SkipWhenUnavailable();
        using var client = App.CreateClient();
        await Calls.FollowAsync(client, Merrow);
        var assumption = Assert
            .Single((await client.GetFromJsonAsync<CompanyThesis>($"/api/companies/{Merrow}/thesis", Cancellation))?.Assumptions ?? [])
            .Id;
        var day = SeedDrop(App, Merrow);
        await using var onTheDay = OnTheDay(App);
        var before = App.Twin.OpenRouter.Received.Count;

        var unjudged = await ResearchedAsync(onTheDay, Merrow, ModelTurn.CallsTools(FinishAnswering("Nic.")));
        var listed = App.Twin.OpenRouter.Received.Skip(before).First();
        var recorded = await Calls.RunAsync(
            client,
            "record-event",
            new
            {
                company = Merrow,
                kind = "price-move",
                title = "Kurs -10,0% w jeden dzień",
                occurredOn = day,
                source = Facts.Source("prices", "Tiingo"),
            },
            "agent"
        );
        var @event = (await Facts.EntryOf(recorded)).Subject?.Id ?? 0;
        var judging = App.Twin.OpenRouter.Received.Count;
        var judged = await ResearchedAsync(
            onTheDay,
            Merrow,
            ModelTurn.CallsTools(
                new ScriptedCall(
                    "assign_verdict",
                    Arguments(
                        new
                        {
                            @event,
                            verdict = "pressures",
                            assumption,
                            reason = "Nie znalazłem przyczyny.",
                        }
                    )
                )
            ),
            ModelTurn.CallsTools(FinishAnswering("Oceniono ruch."))
        );
        var namesTheEvent = App.Twin.OpenRouter.Received.Skip(judging).First();
        var afterJudged = App.Twin.OpenRouter.Received.Count;
        var again = await ResearchedAsync(onTheDay, Merrow, ModelTurn.CallsTools(FinishAnswering("Nic.")));
        var notListed = App.Twin.OpenRouter.Received.Skip(afterJudged).First();
        App.Twin.Tiingo.Forget();

        Assert.True(Asks(listed, day));
        Assert.Equal(ResearchFailure.MoveNotJudged, unjudged.Failure());
        Assert.Contains(namesTheEvent.Messages, message =>
            message.GetProperty("content").GetString()?.Contains($"\"event\":{@event},", StringComparison.Ordinal) == true
        );
        Assert.IsType<ResearchFinished>(judged.State);
        Assert.IsType<ResearchFinished>(again.State);
        Assert.False(Asks(notListed, day));
    }

    [Fact]
    public async Task With_a_thesis_and_no_price_key_the_run_fails_as_not_configured_and_keeps_what_it_recorded()
    {
        const string Kestrel = "KSTL";
        database.SkipWhenUnavailable();
        using var client = App.CreateClient();
        await Calls.FollowAsync(client, Kestrel);
        await using var noKey = With(App, new() { ["Tiingo:ApiKey"] = "" });

        var run = await ResearchedAsync(
            noKey,
            Kestrel,
            ModelTurn.CallsTools(Shares(Filing())),
            ModelTurn.CallsTools(FinishAnswering("Zapisano liczbę akcji."))
        );

        Assert.Equal((ResearchFailure.PricesNotConfigured, 1), (run.Failure(), run.Facts));
    }

    [Fact]
    public async Task With_a_thesis_the_task_holds_the_news_of_the_company_and_its_competitor_since_the_last_research_and_a_question_for_each_part_of_its_ontology()
    {
        const string Brannock = "BRNK";
        database.SkipWhenUnavailable();
        using var client = App.CreateClient();
        var today = App.Twin.Finnhub.Today;
        var askedBeforeTheThesis = App.Twin.Finnhub.Asked.Count;
        await Calls.FollowAsync(client, Brannock);
        await EndedAsync(client, Brannock);
        var askedAfterTheThesis = App.Twin.Finnhub.Asked.Skip(askedBeforeTheThesis).ToList();
        Assert.True(
            (
                await Facts.ObserveAsync(
                    client,
                    new
                    {
                        company = Brannock,
                        indicator = "competitor-arena",
                        subject = new { name = "Condor Glass", ticker = "CNDR" },
                        value = new { text = "soczewki do aparatów" },
                        source = Facts.Press("Condor"),
                    }
                )
            ).IsSuccessStatusCode
        );
        var before = App.Twin.OpenRouter.Received.Count;
        var askedBeforeTheNext = App.Twin.Finnhub.Asked.Count;

        var answered = await ResearchedAsync(App, Brannock, ModelTurn.CallsTools(FinishAnswering("Sprawdzono.", found: 3)));
        var askedInTheNext = App.Twin.Finnhub.Asked.Skip(askedBeforeTheNext).ToList();
        var task = string.Join(
            '\n',
            App.Twin.OpenRouter.Received.Skip(before)
                .First()
                .Messages.Where(message => message.GetProperty("role").GetString() == "user")
                .Select(message => message.GetProperty("content").GetString())
        );
        var beforeTheRefusal = App.Twin.OpenRouter.Received.Count;
        var refusedFirst = await ResearchedAsync(
            App,
            Brannock,
            ModelTurn.CallsTools(Finish("Bez odpowiedzi.")),
            ModelTurn.CallsTools(FinishAnswering("Odpowiedziano po odmowie."))
        );
        var refusal = App
            .Twin.OpenRouter.Received.Skip(beforeTheRefusal)
            .Where(request => request.Body.GetRawText().Contains("Brannock", StringComparison.Ordinal))
            .SelectMany(request => request.Messages.Where(message => message.GetProperty("role").GetString() == "tool"))
            .Select(message => message.GetProperty("content").GetString() ?? "")
            .LastOrDefault(content => content.StartsWith("Not finished", StringComparison.Ordinal));
        var foundWithoutAnswer = await ResearchedAsync(
            App,
            Brannock,
            ModelTurn.CallsTools(FinishAnswering("Znaleziono, ale bez treści.", found: 3, foundAnswer: "  ")) with
            {
                Cost = 1m,
            }
        );

        Assert.Contains(
            "- question 2: What did the competitor Condor Glass Inc. (CNDR) do in soczewki do aparatów?",
            task,
            StringComparison.Ordinal
        );
        Assert.Contains("- question 6: Did anything important happen that no assumption covers?", task, StringComparison.Ordinal);
        Assert.DoesNotContain("- question 7:", task, StringComparison.Ordinal);
        Assert.Contains("Brannock Optics faces a patent suit over its lens coating", task, StringComparison.Ordinal);
        Assert.Contains("Condor Glass cuts prices of camera lenses", task, StringComparison.Ordinal);
        Assert.Equal((true, 3), (answered.Finished(), answered.News));
        Assert.Equal(
            [
                QuestionKind.Assumption,
                QuestionKind.Competitor,
                QuestionKind.Legal,
                QuestionKind.Announcement,
                QuestionKind.PriceMove,
                QuestionKind.OutsideThesis,
                QuestionKind.Own,
            ],
            answered.Questions.Select(question => question.Kind)
        );
        Assert.Equal(
            new ResearchAnswer(QuestionKind.Legal, null, true, "Znaleziono pozew."),
            answered.Questions.Single(question => question.Found)
        );
        Assert.Equal("Condor Glass Inc. (CNDR)", answered.Questions[1].Subject);
        Assert.Equal((true, 7), (refusedFirst.Finished(), refusedFirst.Questions.Count));
        Assert.StartsWith("Not finished: the questions 1, 2, 3, 4, 5, 6 have no answer.", refusal, StringComparison.Ordinal);
        Assert.Equal((true, false), (foundWithoutAnswer.Finished(), foundWithoutAnswer.Questions.Any(question => question.Found)));
        Assert.Equal([new FinnhubAsked(Brannock, Day(today.AddDays(-90)))], askedAfterTheThesis);
        Assert.Equal(
            [new FinnhubAsked(Brannock, Day(today.AddDays(-1))), new FinnhubAsked("CNDR", Day(today.AddDays(-1)))],
            askedInTheNext
        );
    }

    [Fact]
    public async Task With_a_thesis_and_no_news_key_the_run_fails_as_not_configured_and_keeps_what_it_recorded()
    {
        const string Kestrel = "KSTL";
        database.SkipWhenUnavailable();
        using var client = App.CreateClient();
        if ((await client.GetAsync($"/api/companies/{Kestrel}", Cancellation)).StatusCode == HttpStatusCode.NotFound)
        {
            await Calls.FollowAsync(client, Kestrel);
        }
        await using var noKey = With(App, new() { ["Finnhub:ApiKey"] = "" });
        var asked = App.Twin.Finnhub.Asked.Count;

        var run = await ResearchedAsync(
            noKey,
            Kestrel,
            ModelTurn.CallsTools(Shares(Filing())),
            ModelTurn.CallsTools(FinishAnswering("Zapisano liczbę akcji."))
        );

        Assert.Equal((ResearchFailure.NewsNotConfigured, 1), (run.Failure(), run.Facts));
        Assert.Equal(asked, App.Twin.Finnhub.Asked.Count);
    }
}
