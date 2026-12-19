using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;
using System.Text.RegularExpressions;
using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Companies;
using Suwstocks.Ontology.Knowledge;
using Suwstocks.Ontology.Threads;

namespace Suwstocks.Server.Research;

internal sealed partial class ResearchTools(
    SecCompany company,
    SecClient sec,
    WebDocuments documents,
    AlphaVantageClient calls,
    TranscriptStore transcripts,
    ConsensusStore consensus,
    ActionPipeline pipeline,
    ActionRegistry registry,
    EventStore events,
    ThreadStore threads,
    KnowledgeStore knowledge,
    KnowledgeSearch search,
    JsonSerializerOptions json,
    ResearchOptions limits,
    ResearchTally tally,
    IReadOnlyList<ResearchQuestion> questions,
    SourceDay day,
    bool requiresFacts
)
{
    public const string ListFilings = "list_filings";
    public const string ReadFiling = "read_filing";
    public const string ReadCompanyFacts = "read_company_facts";
    public const string ReadTranscript = "read_transcript";
    public const string ReadConsensus = "read_consensus";
    public const string ReadDocument = "read_document";
    public const string RecordFact = "record_observation";
    public const string RecordHappening = "record_event";
    public const string RecordSaid = "record_promise";
    public const string Judge = "assign_verdict";
    public const string Open = "open_thread";
    public const string Extend = "extend_thread";
    public const string Close = "close_thread";
    public const string ReadKnowledge = "read_knowledge";
    public const string ReadRelations = "read_relations";
    public const string SearchKnowledge = "search_knowledge";
    public const string WebSearch = "web_search";
    public const string Finish = "finish";
    public const string NoteNotFound = "note_not_found";
    private const string Proxy = "DEF 14A";
    private static readonly string[] AnnualReports = ["10-K", "20-F", "40-F"];
    private const int ListedFilings = 40;
    private const int FactsPerConcept = 12;
    private const int MaxAnswer = 500;
    private const int ReportedEndSlack = 7;
    private const int MostImageBytes = 5 * 1024 * 1024;
    private const int MostPdfBytes = 32 * 1024 * 1024;
    private const string Whose =
        "ticker: leave it out for this company, or name one of its recorded competitors to read the competitor's own";

    private static readonly HashSet<string> Images = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/png",
        "image/jpeg",
        "image/gif",
        "image/webp",
    };

    private static readonly HashSet<string> OwnershipForms = new(StringComparer.OrdinalIgnoreCase)
    {
        "3",
        "3/A",
        "4",
        "4/A",
        "5",
        "5/A",
        "144",
        "144/A",
    };

    private readonly HashSet<string> notedNotFound = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> formsRead = new(StringComparer.OrdinalIgnoreCase);
    private bool factsRead;

    private readonly Dictionary<string, IReadOnlyList<SecFiling>> filings = new(StringComparer.Ordinal);
    private readonly HashSet<string> seen = new(StringComparer.Ordinal);

    [GeneratedRegex(@"https?://[^\s""'<>\\]+")]
    private static partial Regex Address();

    public void Saw(string text)
    {
        foreach (Match found in Address().Matches(text.Replace("\\u0026", "&", StringComparison.Ordinal)))
        {
            seen.Add(Unfragmented(found.Value.TrimEnd('.', ',', ')', ';')));
        }
    }

    private static string Unfragmented(string address) => address.Split('#')[0];

    public static IReadOnlyList<ChatTool> Definitions(JsonSerializerOptions json, bool judges, bool looksBack) =>
        [
            .. Knowing(json),
            .. judges ? Judging(json) : [],
            .. looksBack ? Closing(json) : [],
            .. judges ? [] : NotFinding(json),
            ChatTool.Of(
                Finish,
                judges
                    ? "Ends the research with a short summary, in English, of what was recorded, an answer to every question of the task by its number, and the questions you asked yourself; a finish without an answer to every question is refused, and nothing found is an answer."
                    : $"Ends the research with a short summary, in English, of what was recorded; every fact of the revenue engines, the capital and the management must be recorded first, and the payer and the offering of every revenue engine you recorded, or named with {NoteNotFound} or listed in notFound (by indicator, such as net-debt, or for one engine as the missing list names it, such as revenue-engine-payer of Subscriptions) when the documents you read do not state it, or the finish is refused.",
                Schema<FinishArguments>(json)
            ),
        ];

    private static IReadOnlyList<ChatTool> Judging(JsonSerializerOptions json) =>
        [
            ChatTool.Of(
                Judge,
                "Gives one event you recorded its verdict for the thesis, with the reason: supports, pressures or breaks one assumption (its id), outside-thesis (important but no assumption covers it) or noise; a refusal says what to correct.",
                Schema<AssignVerdictInput>(json)
            ),
            ChatTool.Of(
                Open,
                "Opens a thread for an event with a verdict other than noise: its assumption's id, with the assumption's new state (state) when the event moves where it stands, or for outside-thesis the proposal (the assumption the story calls for), a short title of the story and one sentence on what happened, in English.",
                Schema<OpenThreadInput>(json)
            ),
            ChatTool.Of(
                Extend,
                "Adds an event with a verdict other than noise to an open thread of the same story, with one sentence in English on what changed; for a thread outside the thesis, send the proposal reworded only when this event changes what it should say; for a thread of an assumption, send the assumption's new state (state) when this event moves where it stands.",
                Schema<ExtendThreadInput>(json)
            ),
        ];

    private static IReadOnlyList<ChatTool> NotFinding(JsonSerializerOptions json) =>
        [
            ChatTool.Of(
                NoteNotFound,
                "Names the facts (by indicator, such as net-debt, or for one revenue engine as the missing list names it, such as revenue-engine-payer of Subscriptions) that the documents you read do not state, so finish counts them as not found.",
                Schema<NotFoundArguments>(json)
            ),
        ];

    private static IReadOnlyList<ChatTool> Closing(JsonSerializerOptions json) =>
        [
            ChatTool.Of(
                Close,
                "Closes an open thread of this company as resolved (as: resolved), when its story ended and no longer bears on the thesis, with the reason in English.",
                Schema<CloseThreadInput>(json)
            ),
        ];

    private static IReadOnlyList<ChatTool> Knowing(JsonSerializerOptions json) =>
        [
            ChatTool.Of(
                ListFilings,
                $"Lists the most recent SEC filings of the company, newest first: accession number, form (10-K, 10-Q, 8-K, or 20-F and 6-K of a foreign company; insider trade notices left out), filing date, report date, description and the url to cite as a source; {Whose}.",
                Schema<ListFilingsArguments>(json)
            ),
            ChatTool.Of(
                ReadFiling,
                $"Reads the text of the main document of one filing named by its accession number from list_filings, from offset (0 first) for length characters (the longest part allowed when length is left out); read from offset 0, it first lists every document of the filing (its exhibits, such as a results release EX-99.1 or a contract EX-10, and its pictures and PDFs, each with its url), which {ReadDocument} reads; with find, it reads nothing and lists where those words occur, each with its offset, so you jump to the part that matters (such as \"Operating and Financial Review\" or \"segment\"); {Whose}.",
                Schema<ReadFilingArguments>(json)
            ),
            ChatTool.Of(
                ReadCompanyFacts,
                "Reads the figures the company reported in XBRL: without concepts it lists the concepts it has; with concepts (such as us-gaap:Revenues or dei:EntityCommonStockSharesOutstanding) their latest values, each with the accession number of its filing; offset and length pick a part as in read_filing.",
                Schema<ReadFactsArguments>(json)
            ),
            ChatTool.Of(
                ReadTranscript,
                $"Reads the whole transcript of the company's earnings call of one fiscal quarter (such as 2026Q3): what management said in its remarks and in answers to analysts, statement by statement, each with its speaker, role and the url to cite as a source of kind transcript. A quarter with no call yet is told so; {Whose}.",
                Schema<TranscriptArguments>(json)
            ),
            ChatTool.Of(
                ReadConsensus,
                $"Reads the analysts' consensus of the company as known today, what the market expects: for each fiscal year and quarter, revenue and earnings per share (average, lowest, highest, how many analysts), for earnings per share also how the average moved and the revisions up and down, and the url to cite as a source of kind consensus; {Whose}.",
                Schema<TickerArguments>(json)
            ),
            ChatTool.Of(
                ReadDocument,
                "Reads one document at an address a tool gave you in this research (a document of a filing that read_filing lists, a page a search found): a web page or text from offset (0 first) for length characters, or with find the offsets where those words occur, as in read_filing; a picture or a PDF is shown to you as it looks, so read a slide, a chart or a scanned page yourself, and cite a figure you read on it with an explanation of where it stands.",
                Schema<ReadDocumentArguments>(json)
            ),
            ChatTool.Of(
                ReadKnowledge,
                "Reads what is already known about the fundamentals of any company by its ticker (this one or a competitor): every expected fact with its observations, sources and which one holds.",
                Schema<TickerArguments>(json)
            ),
            ChatTool.Of(
                ReadRelations,
                "Reads the facts other companies recorded about a company as their competitor (by its ticker): what it wins and loses with, what they compete in and the findings, each with the company that recorded it and its sources.",
                Schema<TickerArguments>(json)
            ),
            ChatTool.Of(
                WebSearch,
                "Searches the web with one query and gives back the pages found, each with its url, title and text.",
                Schema<WebSearchArguments>(json)
            ),
            ChatTool.Of(
                SearchKnowledge,
                "Searches the facts and events of every company by their words, other forms of a word included: the best matches first, each with its company and sources.",
                Schema<SearchKnowledgeArguments>(json)
            ),
            ChatTool.Of(
                RecordFact,
                $"Records a value of one fact about the company, with its source; a refusal says what to correct. {string.Join("; ", Enum.GetValues<Indicator>().Select(IndicatorShape.Of))}.",
                Schema<RecordObservationInput>(json, aboutRivals: true)
            ),
            ChatTool.Of(
                RecordSaid,
                "Records a promise or forecast with a deadline that someone made (the company in a report, an earnings call or a presentation; a regulator, a customer or a bank about the company or a factor it depends on), in their words, with its source; it points at the fact that will settle it, never records the promised value as a fact; a refusal says what to correct.",
                Schema<RecordPromiseInput>(json, aboutRivals: true)
            ),
            ChatTool.Of(
                RecordHappening,
                "Records something that happened to the company (kind, title, day), with its source; a refusal says what to correct.",
                WithoutCodeKinds(Schema<RecordEventInput>(json, aboutRivals: true), json)
            ),
        ];

    public async Task<ToolOutcome> CallAsync(ToolCall call, CancellationToken cancellationToken)
    {
        JsonObject arguments;
        try
        {
            arguments =
                JsonNode.Parse(string.IsNullOrWhiteSpace(call.Function.Arguments) ? "{}" : call.Function.Arguments) as JsonObject ?? [];
        }
        catch (JsonException error)
        {
            return ToolOutcome.Refused(
                ResearchRefusal.ArgumentsInvalid,
                $"The arguments are not a JSON object ({error.Message}): send them again as one."
            );
        }
        return await RunAsync(call.Function.Name, arguments, cancellationToken);
    }

    private async Task<ToolOutcome> NoteAsync(NotFoundArguments? arguments, CancellationToken cancellationToken)
    {
        var engines = Engines(await knowledge.KnowledgeAsync(company.Ticker, asOf: null, cancellationToken));
        var required = RequiredFacts
            .All.Where(indicator => engines.Count == 0 || !PerEngineFacts.Contains(indicator))
            .Select(KebabCase.Of)
            .ToList();
        var named = (arguments?.Indicators ?? []).Select(indicator => indicator.Trim()).ToList();
        var unknown = named.Where(indicator => !Known(indicator, required, engines)).ToList();
        if (named.Count == 0 || unknown.Count > 0)
        {
            var perEngine =
                engines.Count == 0
                    ? "no revenue engine is recorded yet"
                    : $"each recorded revenue engine's payer and offering go by the engine, such as {PerEngine(KebabCase.Of(Indicator.RevenueEnginePayer), engines[0].Name)}; the recorded engines are {ResearchPrompt.Listed([.. engines.Select(engine => engine.Name)])}";
            return ToolOutcome.Refused(
                ResearchRefusal.IndicatorUnknown,
                $"Refused, nothing changed: name facts by their indicators, which are {string.Join(", ", required)}; {perEngine}."
            );
        }
        if (Unread(named) is { Count: > 0 } unread)
        {
            return ToolOutcome.Refused(ResearchRefusal.NotRead, $"Refused, nothing noted: {string.Join(" ", unread)}");
        }
        notedNotFound.UnionWith(named);
        return ToolOutcome.Answer($"Noted as not found: {string.Join(", ", named)}. Finish counts them as not found; read on.");
    }

    private async Task<ToolOutcome> RunAsync(string tool, JsonObject arguments, CancellationToken cancellationToken) =>
        tool switch
        {
            ListFilings => await ListAsync(Parsed<ListFilingsArguments>(arguments)?.Ticker, cancellationToken),
            ReadFiling => await ReadAsync(arguments, cancellationToken),
            ReadCompanyFacts => await FactsAsync(arguments, cancellationToken),
            ReadTranscript => await TranscriptAsync(Parsed<TranscriptArguments>(arguments), cancellationToken),
            ReadConsensus => await ConsensusAsync(Parsed<TickerArguments>(arguments)?.Ticker, cancellationToken),
            ReadDocument => await DocumentAsync(Parsed<ReadDocumentArguments>(arguments), cancellationToken),
            ReadKnowledge => await ByTickerAsync(Parsed<TickerArguments>(arguments)?.Ticker, ticker =>
                knowledge.KnowledgeAsync(ticker, asOf: null, cancellationToken)
            ),
            ReadRelations => await ByTickerAsync(Parsed<TickerArguments>(arguments)?.Ticker, ticker =>
                search.RelationsAsync(ticker, cancellationToken)
            ),
            SearchKnowledge => ToolOutcome.Answer(
                JsonSerializer.Serialize(
                    await search.FindAsync(Parsed<SearchKnowledgeArguments>(arguments)?.Text ?? "", cancellationToken),
                    json
                )
            ),
            RecordFact => await RecordAsync(
                registry.Actions.OfType<RecordObservation>().Single(),
                arguments,
                input => tally.Fact(input.Source?.Url),
                cancellationToken,
                aboutRivals: true,
                explain: (input, reason) =>
                    reason is ActionRefusal.ValueInvalid or ActionRefusal.PeriodInvalid && input.Indicator is { } indicator
                        ? IndicatorShape.Of(indicator)
                        : null
            ),
            RecordSaid => await RecordAsync(
                registry.Actions.OfType<RecordPromise>().Single(),
                arguments,
                input => tally.Fact(input.Source?.Url),
                cancellationToken,
                aboutRivals: true
            ),
            RecordHappening => await RecordAsync(
                registry.Actions.OfType<RecordEvent>().Single(),
                arguments,
                input => tally.Event(input.Source?.Url),
                cancellationToken,
                aboutRivals: true
            ),
            Judge => await JudgeAsync(
                registry.Actions.OfType<AssignVerdict>().Single(),
                arguments,
                input => (input.Event, null),
                cancellationToken
            ),
            Open => await JudgeAsync(
                registry.Actions.OfType<OpenThread>().Single(),
                arguments,
                input => (input.Event, null),
                cancellationToken
            ),
            Extend => await JudgeAsync(
                registry.Actions.OfType<ExtendThread>().Single(),
                arguments,
                input => (input.Event, input.Thread),
                cancellationToken
            ),
            Close => await RecordAsync(
                registry.Actions.OfType<CloseThread>().Single(),
                arguments,
                _ => { },
                cancellationToken,
                input => OwnThreadAsync(input.Thread, cancellationToken)
            ),
            Finish => await FinishedAsync(Parsed<FinishArguments>(arguments), cancellationToken),
            NoteNotFound when requiresFacts => await NoteAsync(Parsed<NotFoundArguments>(arguments), cancellationToken),
            _ => ToolOutcome.Refused(ResearchRefusal.ToolUnknown, $"There is no tool {tool}: use one of the tools this request lists."),
        };

    public async Task<IReadOnlyList<string>> MissingAsync(IReadOnlyList<string> notFound, CancellationToken cancellationToken)
    {
        if (!requiresFacts)
        {
            return [];
        }
        var known = await knowledge.KnowledgeAsync(company.Ticker, asOf: null, cancellationToken);
        var engines = Engines(known);
        var recorded = known
            .RevenueEngines.SelectMany(engine => engine.Slots)
            .Concat(known.Capital)
            .Concat(known.Management)
            .Where(slot => slot.Observations.Count > 0)
            .Select(slot => KebabCase.Of(slot.Indicator))
            .ToHashSet();
        bool Named(string fact)
        {
            return notedNotFound.Contains(fact) || notFound.Contains(fact, StringComparer.OrdinalIgnoreCase);
        }
        return
        [
            .. RequiredFacts
                .All.Where(indicator => engines.Count == 0 || !PerEngineFacts.Contains(indicator))
                .Select(KebabCase.Of)
                .Where(indicator => !recorded.Contains(indicator) && !Named(indicator)),
            .. engines.SelectMany(engine =>
                PerEngineFacts
                    .Where(indicator => !engine.Slots.Any(slot => slot.Indicator == indicator && slot.Observations.Count > 0))
                    .Select(indicator => PerEngine(KebabCase.Of(indicator), engine.Name))
                    .Where(fact => !Named(fact))
            ),
        ];
    }

    private static readonly Indicator[] PerEngineFacts = [Indicator.RevenueEnginePayer, Indicator.RevenueEngineOffering];

    private const string OfEngine = " of ";

    private static string PerEngine(string indicator, string engine) => indicator + OfEngine + engine;

    private sealed record Engine(string Name, IReadOnlyList<Slot> Slots);

    private static List<Engine> Engines(CompanyKnowledge known) =>
        [
            .. known
                .RevenueEngines.Where(engine => engine.Slots.Any(slot => slot.Observations.Count > 0))
                .SelectMany(engine => engine.Name is { } name ? [new Engine(name, engine.Slots)] : Array.Empty<Engine>()),
        ];

    private static (string Indicator, string? Engine) Parsed(string named) =>
        named.IndexOf(OfEngine, StringComparison.OrdinalIgnoreCase) is var at and > 0
            ? (named[..at], named[(at + OfEngine.Length)..])
            : (named, null);

    private static bool Known(string named, List<string> required, List<Engine> engines) =>
        Parsed(named) switch
        {
            (var indicator, null) => required.Contains(indicator, StringComparer.OrdinalIgnoreCase),
            (var indicator, var engine) => PerEngineFacts.Select(KebabCase.Of).Contains(indicator, StringComparer.OrdinalIgnoreCase)
                && engines.Any(recorded => string.Equals(recorded.Name, engine, StringComparison.OrdinalIgnoreCase)),
        };

    public async Task<ToolOutcome> FinishedAsync(FinishArguments? arguments, CancellationToken cancellationToken)
    {
        if (tally.Closing)
        {
            return Finished(arguments);
        }
        var named = arguments?.NotFound ?? [];
        var missing = await MissingAsync(named, cancellationToken);
        if (missing.Count > 0)
        {
            return ToolOutcome.Refused(
                ResearchRefusal.FinishIncomplete,
                $"Not finished: the facts {ResearchPrompt.Listed(missing)} are neither recorded nor listed in notFound. "
                    + "Record each from a document you read, or, when the documents do not state it, call finish again with it in notFound; never record a value the documents do not state, such as a zero."
            );
        }
        if (Unanswered(arguments) is { } refused)
        {
            return refused;
        }
        if (Unread(named) is { Count: > 0 } unread)
        {
            return ToolOutcome.Refused(ResearchRefusal.NotRead, $"Not finished: {string.Join(" ", unread)}");
        }
        return Finished(arguments);
    }

    private List<string> Unread(IReadOnlyList<string> indicators)
    {
        var named = indicators.Select(indicator => Parsed(indicator.Trim()).Indicator).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (named.Count == 0)
        {
            return [];
        }
        if (!filings.ContainsKey(company.Ticker.Value))
        {
            return
            [
                $"{string.Join(", ", named)} may be named not found only after reading where they would be stated: call {ListFilings} first, then read the filings that would state them.",
            ];
        }
        var management = RequiredFacts.Management.Select(KebabCase.Of).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var groups = new (List<string> Facts, string[] Forms, bool OrFigures)[]
        {
            ([.. named.Where(management.Contains)], [Proxy, .. AnnualReports], false),
            ([.. named.Where(indicator => !management.Contains(indicator))], AnnualReports, true),
        };
        return
        [
            .. groups
                .Where(group => group.Facts.Count > 0 && !Looked(group.Forms, group.OrFigures))
                .Select(group =>
                    $"{string.Join(", ", group.Facts)} may be named not found only after reading where they would be stated: read the company's {string.Join(" or ", group.Forms)} filing{(group.OrFigures ? $" or its figures with {ReadCompanyFacts}" : "")} first."
                ),
        ];
    }

    private bool Looked(string[] forms, bool orFigures) =>
        (orFigures && factsRead)
        || formsRead.Any(read => forms.Any(form => read.StartsWith(form, StringComparison.OrdinalIgnoreCase)))
        || !filings
            .GetValueOrDefault(company.Ticker.Value, [])
            .Any(filing => forms.Any(form => filing.Form.StartsWith(form, StringComparison.OrdinalIgnoreCase)));

    public ResearchEnd Closed()
    {
        tally.Answers = [.. questions.Select(question => new ResearchAnswer(question.Kind, question.Subject, false, null))];
        return ResearchEnd.Finished(null);
    }

    private static Dictionary<int, AnswerArguments> AnswersOf(FinishArguments? arguments) =>
        (arguments?.Answers ?? []).GroupBy(answer => answer.Question).ToDictionary(group => group.Key, group => group.First());

    private ToolOutcome? Unanswered(FinishArguments? arguments)
    {
        var answers = AnswersOf(arguments);
        var unanswered = questions.Where(question => !Answered(answers.GetValueOrDefault(question.Number))).ToList();
        return unanswered.Count == 0
            ? null
            : ToolOutcome.Refused(
                ResearchRefusal.FinishIncomplete,
                $"Not finished: the questions {string.Join(", ", unanswered.Select(question => question.Number))} have no answer. "
                    + "Call finish again with an answer to every question of the task; when nothing was found, found is false and the answer says so, such as \"Nothing found in the researched period.\""
            );
    }

    private ToolOutcome Finished(FinishArguments? arguments)
    {
        if (Unanswered(arguments) is { } refused)
        {
            return refused;
        }
        var summary = arguments?.Summary;
        var answers = AnswersOf(arguments);
        tally.Answers =
        [
            .. questions.Select(question => new ResearchAnswer(
                question.Kind,
                question.Subject,
                answers[question.Number].Found,
                Trimmed(answers[question.Number].Answer)
            )),
            .. questions.Count == 0
                ? []
                : (arguments?.OwnQuestions ?? [])
                    .Where(own => Trimmed(own.Question) is not null)
                    .Select(own => new ResearchAnswer(QuestionKind.Own, Trimmed(own.Question), own.Found, Trimmed(own.Answer))),
        ];
        return ToolOutcome.Ends(ResearchEnd.Finished(summary));
    }

    private async Task<ToolOutcome> ByTickerAsync<T>(string? ticker, Func<Ticker, Task<T>> read) =>
        Ticker.Parse(ticker) is { } known
            ? ToolOutcome.Answer(JsonSerializer.Serialize(await read(known), json))
            : ToolOutcome.Refused(ActionRefusal.TickerInvalid, $"\"{ticker}\" is not a US ticker: send one such as AAPL.");

    private static bool Answered(AnswerArguments? answer) => answer is not null && (!answer.Found || Trimmed(answer.Answer) is not null);

    private static string? Trimmed(string? text) =>
        text?.Trim() is { Length: > 0 } trimmed ? trimmed[..Math.Min(trimmed.Length, MaxAnswer)] : null;

    private static JsonElement WithoutCodeKinds(JsonElement schema, JsonSerializerOptions json)
    {
        var shape = JsonNode.Parse(schema.GetRawText());
        var collectedByCode = Enum.GetValues<EventKind>()
            .Where(kind => kind.CollectedByCode())
            .Select(kind => JsonSerializer.SerializeToNode(kind, json)?.GetValue<string>())
            .ToHashSet();
        if (shape?["properties"]?["kind"]?["enum"] is JsonArray kinds)
        {
            foreach (var kind in kinds.Where(kind => collectedByCode.Contains(kind?.GetValue<string>())).ToList())
            {
                kinds.Remove(kind);
            }
        }
        return JsonSerializer.SerializeToElement(shape);
    }

    private static JsonElement Schema<T>(JsonSerializerOptions json, bool aboutRivals = false)
    {
        var schema = json.GetJsonSchemaAsNode(typeof(T), new JsonSchemaExporterOptions { TreatNullObliviousAsNonNullable = true });
        if (schema is JsonObject shape)
        {
            if (shape["properties"] is JsonObject properties)
            {
                properties.Remove("company");
                if (aboutRivals)
                {
                    properties["company"] = new JsonObject
                    {
                        ["type"] = "string",
                        ["description"] =
                            "Leave it out for this company; the ticker of one of its recorded competitors records what is about that competitor itself (its own revenue, management or an event of its own) in the competitor's knowledge, while how the two compete goes to this company's competitor facts.",
                    };
                }
            }
            if (
                shape["required"] is JsonArray required
                && required.FirstOrDefault(name => name?.GetValue<string>() == "company") is { } named
            )
            {
                required.Remove(named);
            }
        }
        return JsonSerializer.SerializeToElement(schema);
    }

    private T? Parsed<T>(JsonObject arguments)
        where T : class
    {
        try
        {
            return arguments.Deserialize<T>(json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private async Task<SecCompany?> WhoseAsync(string? asked, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(asked) || company.Ticker.IsListedAs(asked.Trim()))
        {
            return company;
        }
        if (Ticker.Parse(asked) is not { } ticker)
        {
            return null;
        }
        var rivals = (await knowledge.KnowledgeAsync(company.Ticker, asOf: null, cancellationToken)).Competitors.Select(rival =>
            rival.Competitor?.Ticker
        );
        if (!rivals.OfType<string>().Any(ticker.IsListedAs))
        {
            return null;
        }
        return (await sec.FindCompanyAsync(ticker, cancellationToken)).Match(found => (SecCompany?)found, _ => null);
    }

    private static ToolOutcome NotRival(string? asked) =>
        ToolOutcome.Refused(
            ResearchRefusal.NotCompetitor,
            $"Refused, nothing changed: \"{asked}\" is neither this company nor one of its recorded competitors listed by the SEC; record it as a competitor first, or leave the ticker out."
        );

    private async Task<ServiceReply<IReadOnlyList<SecFiling>, SecFailure>> FilingsAsync(
        SecCompany whose,
        CancellationToken cancellationToken
    )
    {
        if (filings.TryGetValue(whose.Ticker.Value, out var known))
        {
            return ServiceReply<IReadOnlyList<SecFiling>, SecFailure>.Of(known);
        }
        var listed = (await sec.ListFilingsAsync(whose.Cik, cancellationToken)).Match(
            found => ServiceReply<IReadOnlyList<SecFiling>, SecFailure>.Of([.. found.Where(filing => day.Knows(filing.FilingDate))]),
            ServiceReply<IReadOnlyList<SecFiling>, SecFailure>.Of
        );
        if (listed.Match<IReadOnlyList<SecFiling>?>(found => found, failure => failure == SecFailure.NotFound ? [] : null) is { } kept)
        {
            filings[whose.Ticker.Value] = kept;
        }
        return listed;
    }

    private async Task<ToolOutcome> ListAsync(string? ticker, CancellationToken cancellationToken) =>
        await WhoseAsync(ticker, cancellationToken) is not { } whose ? NotRival(ticker) : await ListAsync(whose, cancellationToken);

    private async Task<ToolOutcome> ListAsync(SecCompany whose, CancellationToken cancellationToken) =>
        (await FilingsAsync(whose, cancellationToken)).Match(
            found =>
                ToolOutcome.Answer(
                    JsonSerializer.Serialize(
                        found
                            .Where(filing => !OwnershipForms.Contains(filing.Form))
                            .Take(ListedFilings)
                            .Select(filing => new ListedFiling(
                                filing.AccessionNumber,
                                filing.Form,
                                filing.FilingDate,
                                filing.ReportDate,
                                filing.Description,
                                sec.DocumentAddress(filing)
                            )),
                        json
                    )
                ),
            failure =>
                failure == SecFailure.NotFound
                    ? ToolOutcome.Answer("The SEC lists no filings of this company.")
                    : ToolOutcome.Ends(ResearchEnd.Failed(ResearchFailures.Of(failure)))
        );

    private async Task<ToolOutcome> ReadAsync(JsonObject arguments, CancellationToken cancellationToken)
    {
        var asked = Parsed<ReadFilingArguments>(arguments);
        if (await WhoseAsync(asked?.Ticker, cancellationToken) is not { } whose)
        {
            return NotRival(asked?.Ticker);
        }
        var listed = await FilingsAsync(whose, cancellationToken);
        var failed = listed.Match(_ => (SecFailure?)null, failure => failure);
        if (failed is { } failure and not SecFailure.NotFound)
        {
            return ToolOutcome.Ends(ResearchEnd.Failed(ResearchFailures.Of(failure)));
        }
        if (
            filings
                .GetValueOrDefault(whose.Ticker.Value, [])
                .FirstOrDefault(filing => filing.AccessionNumber == asked?.AccessionNumber?.Trim())
            is not { } chosen
        )
        {
            return ToolOutcome.Refused(
                ResearchRefusal.FilingUnknown,
                $"No filing has this accession number: call {ListFilings} and use one of its accessionNumber values."
            );
        }
        var read = await sec.ReadDocumentAsync(chosen, cancellationToken);
        if (read.Match(_ => true, _ => false) && whose == company)
        {
            formsRead.Add(chosen.Form);
        }
        var find = asked?.Find?.Trim();
        var listing = find is { Length: > 0 } || (asked?.Offset ?? 0) > 0 ? "" : await DocumentsAsync(chosen, cancellationToken);
        return read.Match(
            html =>
                ToolOutcome.Answer(
                    find is { Length: > 0 }
                        ? FilingText.Find(FilingText.Of(html), find, $"call {ReadFiling} with that offset")
                        : listing
                            + FilingText.Slice(
                                FilingText.Of(html),
                                asked?.Offset ?? 0,
                                limits.ReadLength(asked?.Length),
                                $"call {ReadFiling} again"
                            )
                ),
            failure =>
                failure == SecFailure.NotFound
                    ? ToolOutcome.Answer("The SEC has no document at this filing's address: read another filing.")
                    : ToolOutcome.Ends(ResearchEnd.Failed(ResearchFailures.Of(failure)))
        );
    }

    private async Task<string> DocumentsAsync(SecFiling filing, CancellationToken cancellationToken) =>
        (await sec.DocumentsAsync(filing, cancellationToken)).Match(
            found =>
                found.Count == 0
                    ? ""
                    : $"The documents of this filing ({ReadDocument} reads any of them by its url):\n"
                        + string.Join(
                            '\n',
                            found.Select(document =>
                                $"- {document.Type} {document.File}{(document.Description is { } said && said != document.Type ? $" ({said})" : "")}: {document.Url}"
                            )
                        )
                        + "\n\nThe main document:\n",
            _ => ""
        );

    private async Task<ToolOutcome> DocumentAsync(ReadDocumentArguments? asked, CancellationToken cancellationToken)
    {
        if (!Uri.TryCreate(asked?.Url?.Trim(), UriKind.Absolute, out var address) || !seen.Contains(Unfragmented(address.AbsoluteUri)))
        {
            return ToolOutcome.Refused(
                ResearchRefusal.AddressUnseen,
                "Refused: read only an address a tool gave you in this research, such as a document read_filing lists or a page a search found."
            );
        }
        if (day.Replay && !sec.Holds(address))
        {
            return ToolOutcome.Refused(
                ResearchRefusal.AddressOffline,
                "Refused: this research looks back at a past day, so only the documents of SEC filings can be read."
            );
        }
        FetchedDocument? fetched;
        if (sec.Holds(address))
        {
            var read = await sec.FetchAsync(address, cancellationToken);
            if (read.Match(_ => (SecFailure?)null, failure => failure) is { } failure and not SecFailure.NotFound)
            {
                return ToolOutcome.Ends(ResearchEnd.Failed(ResearchFailures.Of(failure)));
            }
            fetched = read.Match(found => (FetchedDocument?)found, _ => null);
        }
        else
        {
            fetched = await documents.FetchAsync(address, cancellationToken);
        }
        if (fetched is null)
        {
            return ToolOutcome.Answer("Nothing could be read at this address: read another document.");
        }
        var kind = fetched.MediaType.ToLowerInvariant();
        if (kind == "application/pdf" || Images.Contains(kind))
        {
            return fetched.Bytes.Length > (kind == "application/pdf" ? MostPdfBytes : MostImageBytes)
                ? ToolOutcome.Answer($"The document is {kind} of {fetched.Bytes.Length} bytes, too large to be shown: read another one.")
                : ToolOutcome.Showing(
                    $"The document at {address.AbsoluteUri}, {kind} of {fetched.Bytes.Length} bytes, is shown as it looks.",
                    new Shown(kind, fetched.Bytes)
                );
        }
        if (!kind.StartsWith("text/", StringComparison.Ordinal) && kind != "application/xhtml+xml")
        {
            return ToolOutcome.Answer($"The document is {(kind.Length == 0 ? "of no stated kind" : kind)}, which cannot be read.");
        }
        var raw = System.Text.Encoding.UTF8.GetString(fetched.Bytes);
        var text = kind.Contains("html", StringComparison.Ordinal) ? FilingText.Of(raw) : raw;
        return ToolOutcome.Answer(
            asked?.Find?.Trim() is { Length: > 0 } find
                ? FilingText.Find(text, find, $"call {ReadDocument} with that offset")
                : FilingText.Slice(text, asked?.Offset ?? 0, limits.ReadLength(asked?.Length), $"call {ReadDocument} again")
        );
    }

    private async Task<ToolOutcome> FactsAsync(JsonObject arguments, CancellationToken cancellationToken)
    {
        var asked = Parsed<ReadFactsArguments>(arguments);
        var read = await sec.ReadFactsAsync(company.Cik, cancellationToken);
        factsRead |= read.Match(_ => true, failure => failure == SecFailure.NotFound);
        return read.Match(
            found =>
                ToolOutcome.Answer(
                    FilingText.Slice(
                        Facts(found, asked?.Concepts ?? []),
                        asked?.Offset ?? 0,
                        limits.ReadLength(asked?.Length),
                        $"call {ReadCompanyFacts} again"
                    )
                ),
            failure =>
                failure == SecFailure.NotFound
                    ? ToolOutcome.Answer("This company reports no XBRL figures: read its filings instead.")
                    : ToolOutcome.Ends(ResearchEnd.Failed(ResearchFailures.Of(failure)))
        );
    }

    private async Task<ToolOutcome> TranscriptAsync(TranscriptArguments? asked, CancellationToken cancellationToken)
    {
        if (await WhoseAsync(asked?.Ticker, cancellationToken) is not { } whose)
        {
            return NotRival(asked?.Ticker);
        }
        if (FiscalQuarter.Parse(asked?.Quarter) is not { } quarter)
        {
            return ToolOutcome.Refused(ResearchRefusal.QuarterInvalid, "Send the fiscal quarter as YYYYQn, such as 2026Q3.");
        }
        if (day.Replay && !await ReportedAsync(whose, quarter, cancellationToken))
        {
            return ToolOutcome.Answer(Unread(whose, AlphaVantageFailure.NotFound, quarter));
        }
        if (await transcripts.TranscriptAsync(whose.Ticker, quarter, cancellationToken) is not { } kept)
        {
            var fetched = await calls.TranscriptAsync(whose.Ticker.Value, quarter, cancellationToken);
            if (fetched.Match(_ => (AlphaVantageFailure?)null, failure => failure) is { } failure)
            {
                return ToolOutcome.Answer(Unread(whose, failure, quarter));
            }
            await pipeline.RunAsync(
                registry.Actions.OfType<KeepTranscript>().Single(),
                Actor.Agent,
                new KeepTranscriptInput(
                    whose.Ticker.Value,
                    quarter,
                    calls.TranscriptAddress(whose.Ticker.Value, quarter),
                    fetched.Match(statements => statements, _ => [])
                ),
                cancellationToken
            );
            kept = await transcripts.TranscriptAsync(whose.Ticker, quarter, cancellationToken);
            if (kept is null)
            {
                return ToolOutcome.Answer(Unread(whose, AlphaVantageFailure.Unavailable, quarter));
            }
        }
        return ToolOutcome.Answer(
            $"The earnings call of {whose.Ticker.Value} for {quarter}, {kept.Statements.Count} statements. Cite a statement as the source of what management states: its url, kind transcript, a title such as \"Earnings call {quarter}\" and the day of the call.\n\n"
                + JsonSerializer.Serialize(
                    kept.Statements.Select(statement => new ListedStatement(
                        statement.Number,
                        statement.Speaker,
                        statement.Role,
                        statement.UrlIn(kept.Url),
                        statement.Words
                    )),
                    json
                )
        );
    }

    private async Task<ToolOutcome> ConsensusAsync(string? asked, CancellationToken cancellationToken)
    {
        if (await WhoseAsync(asked, cancellationToken) is not { } whose)
        {
            return NotRival(asked);
        }
        if (await consensus.ConsensusAsync(whose.Ticker, day.Today, cancellationToken) is not { } kept)
        {
            var fetched = await calls.ConsensusAsync(whose.Ticker.Value, cancellationToken);
            if (fetched.Match(_ => (AlphaVantageFailure?)null, failure => failure) is { } failure)
            {
                return ToolOutcome.Answer(NoConsensus(whose, failure));
            }
            var periods = ConsensusPeriods.Of(fetched.Match(estimates => estimates, _ => []));
            if (day.Replay)
            {
                if (await ReportedEndsAsync(whose, cancellationToken) is not { } reported)
                {
                    return ToolOutcome.Answer(NoConsensus(whose, AlphaVantageFailure.Unavailable));
                }
                periods =
                [
                    .. periods.Where(period => reported.Any(end => Math.Abs(end.DayNumber - period.Ends.DayNumber) <= ReportedEndSlack)),
                ];
            }
            if (periods.Count == 0)
            {
                return ToolOutcome.Answer(NoConsensus(whose, AlphaVantageFailure.NotFound));
            }
            await pipeline.RunAsync(
                registry.Actions.OfType<KeepConsensus>().Single(),
                Actor.Agent,
                new KeepConsensusInput(
                    whose.Ticker.Value,
                    day.Today,
                    new Uri($"{calls.ConsensusAddress(whose.Ticker.Value).AbsoluteUri}#read-{day.Today:yyyy-MM-dd}"),
                    periods
                ),
                cancellationToken
            );
            kept = await consensus.ConsensusAsync(whose.Ticker, day.Today, cancellationToken);
            if (kept is null)
            {
                return ToolOutcome.Answer(NoConsensus(whose, AlphaVantageFailure.Unavailable));
            }
        }
        var past = day.Replay
            ? $" The source keeps no forecasts of later periods as they stood on {day.Today:yyyy-MM-dd}: only the last consensus of each period the company reported by then."
            : "";
        return ToolOutcome.Answer(
            $"The analysts' consensus of {whose.Ticker.Value} as read on {day.Today:yyyy-MM-dd}, url {kept.Url.AbsoluteUri}: each period (a fiscal year as 2027, a quarter as 2026-Q3) with the day it ends; revenue in US dollars.{past} It is what the market expects, not a fact about the company and never advice. When the thesis rests on what the market expects, record it with record_promise: author kind analysts named \"Analysts' consensus\", words with the average and how many analysts, the company's revenue of that period as target with its lowest and highest estimate as low and high, the day the period ends as deadline, and as source this url, kind consensus, a title such as \"Analysts' consensus of {day.Today:yyyy-MM-dd}\", publishedOn {day.Today:yyyy-MM-dd} and an explanation naming the period, the average, the range and how many analysts.\n\n"
                + JsonSerializer.Serialize(kept.Periods, json)
        );
    }

    private async Task<IReadOnlyList<DateOnly>?> ReportedEndsAsync(SecCompany whose, CancellationToken cancellationToken) =>
        (await sec.ReadFactsAsync(whose.Cik, cancellationToken)).Match(
            found =>
                (IReadOnlyList<DateOnly>?)
                    [
                        .. found
                            .Facts.Values.SelectMany(concepts => concepts.Values)
                            .SelectMany(concept => concept.Units.Values.SelectMany(facts => facts))
                            .Where(fact => day.Knows(fact.Filed))
                            .Select(fact => fact.End)
                            .Distinct(),
                    ],
            _ => null
        );

    private static string NoConsensus(SecCompany whose, AlphaVantageFailure failure) =>
        failure switch
        {
            AlphaVantageFailure.NotFound => $"There is no analysts' consensus of {whose.Ticker.Value}: work without it.",
            AlphaVantageFailure.NotConfigured => "The analysts' consensus is not available in this app: work from the filings.",
            AlphaVantageFailure.RateLimited => "The analysts' consensus cannot be read again today: work from what you have read.",
            AlphaVantageFailure.Unavailable => "The analysts' consensus did not answer: work from the filings.",
            _ => throw new UnreachableException($"The failure {failure} has no answer about the consensus: add it here."),
        };

    private async Task<bool> ReportedAsync(SecCompany whose, string quarter, CancellationToken cancellationToken)
    {
        var period = quarter.EndsWith("Q4", StringComparison.Ordinal) ? "FY" : quarter[^2..];
        var year = int.Parse(quarter[..4], CultureInfo.InvariantCulture);
        return (await sec.ReadFactsAsync(whose.Cik, cancellationToken)).Match(
            found =>
                found.Facts.Values.Any(concepts =>
                    concepts.Values.Any(concept =>
                        concept.Units.Values.Any(facts =>
                            facts.Any(fact => fact.FiscalYear == year && fact.FiscalPeriod == period && day.Knows(fact.Filed))
                        )
                    )
                ),
            _ => false
        );
    }

    private static string Unread(SecCompany whose, AlphaVantageFailure failure, string quarter) =>
        failure switch
        {
            AlphaVantageFailure.NotFound =>
                $"There is no transcript of {whose.Ticker.Value} for {quarter}: the call may not have happened yet, or the company names its quarters otherwise; try the quarter before.",
            AlphaVantageFailure.NotConfigured => "Call transcripts are not available in this app: work from the filings.",
            AlphaVantageFailure.RateLimited => "The transcripts of today are used up: work from what you have read.",
            AlphaVantageFailure.Unavailable => "The transcripts did not answer: work from the filings.",
            _ => throw new UnreachableException($"The transcript failure {failure} has no answer: add it here."),
        };

    private string Facts(SecCompanyFacts found, IReadOnlyList<string> concepts)
    {
        var all = found.Facts.SelectMany(taxonomy =>
            taxonomy
                .Value.Where(concept => concept.Value.Units.Values.Any(facts => facts.Any(fact => day.Knows(fact.Filed))))
                .Select(concept => (Name: $"{taxonomy.Key}:{concept.Key}", Short: concept.Key, concept.Value))
        );
        if (concepts.Count == 0)
        {
            return string.Join('\n', all.Select(concept => $"{concept.Name} {concept.Value.Label}".TrimEnd()));
        }
        var wanted = concepts.Select(name => name.Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return JsonSerializer.Serialize(
            all.Where(concept => wanted.Contains(concept.Name) || wanted.Contains(concept.Short))
                .SelectMany(concept =>
                    concept.Value.Units.Select(unit => new ListedConcept(
                        concept.Name,
                        unit.Key,
                        [
                            .. unit
                                .Value.Where(fact => day.Knows(fact.Filed))
                                .OrderByDescending(fact => fact.Filed)
                                .ThenByDescending(fact => fact.End)
                                .Take(FactsPerConcept),
                        ]
                    ))
                ),
            json
        );
    }

    private Task<ToolOutcome> JudgeAsync<TInput>(
        ActionDefinition<TInput> action,
        JsonObject arguments,
        Func<TInput, (long Event, long? Thread)> subjects,
        CancellationToken cancellationToken
    )
        where TInput : class, IActionInput =>
        RecordAsync(action, arguments, _ => { }, cancellationToken, input => ForeignAsync(subjects(input), cancellationToken));

    private async Task<ActionRefusal?> ForeignAsync((long Event, long? Thread) subjects, CancellationToken cancellationToken)
    {
        if (
            !(await events.EventsAsync(company.Ticker, null, cancellationToken)).Any(one =>
                one.Id == subjects.Event && one.MergedAt is null
            )
        )
        {
            return ActionRefusal.EventUnknown;
        }
        if (
            subjects.Thread is { } thread
            && !(await threads.ThreadsAsync(company.Ticker, cancellationToken)).Threads.Any(one => one.Id == thread)
        )
        {
            return ActionRefusal.ThreadUnknown;
        }
        return null;
    }

    private async Task<ActionRefusal?> OwnThreadAsync(long thread, CancellationToken cancellationToken) =>
        (await threads.ThreadsAsync(company.Ticker, cancellationToken)).Threads.Any(one => one.Id == thread)
            ? null
            : ActionRefusal.ThreadUnknown;

    private async Task<ToolOutcome> RecordAsync<TInput>(
        ActionDefinition<TInput> action,
        JsonObject arguments,
        Action<TInput> recorded,
        CancellationToken cancellationToken,
        Func<TInput, Task<ActionRefusal?>>? foreign = null,
        Func<TInput, ActionRefusal, string?>? explain = null,
        bool aboutRivals = false
    )
        where TInput : class, IActionInput
    {
        var named = aboutRivals && arguments["company"] is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;
        if (await WhoseAsync(named, cancellationToken) is not { } whose)
        {
            return NotRival(named);
        }
        arguments["company"] = whose.Ticker.Value;
        TInput? input;
        try
        {
            input = arguments.Deserialize<TInput>(json);
        }
        catch (JsonException error)
        {
            return ToolOutcome.Refused(
                ResearchRefusal.ArgumentsInvalid,
                $"Refused, nothing changed: the arguments do not fit the tool's parameters ({error.Message})."
            );
        }
        if (input is null)
        {
            return ToolOutcome.Refused(
                ResearchRefusal.ArgumentsInvalid,
                "Refused, nothing changed: send the arguments the tool's parameters describe."
            );
        }
        if (foreign is not null && await foreign(input) is { } refusal)
        {
            return Refused(refusal);
        }
        var outcome = await pipeline.RunAsync(action, Actor.Agent, input, cancellationToken);
        return await outcome.Match(
            async entry =>
            {
                recorded(input);
                return ToolOutcome.Changed(
                    entry.Subject is { } subject
                        ? $"Done: {KebabCase.Of(subject.Kind)} {subject.Id}{await ThreadOfAsync(subject, cancellationToken)}."
                        : "Done.",
                    entry.Id
                );
            },
            reason => Task.FromResult(Refused(reason, explain?.Invoke(input, reason)))
        );
    }

    private async Task<string> ThreadOfAsync(JournalSubject subject, CancellationToken cancellationToken) =>
        subject.Kind == JournalSubjectKind.ThreadEntry
        && (await threads.ThreadsAsync(company.Ticker, cancellationToken)).Threads.FirstOrDefault(thread =>
            thread.Timeline.Any(one => one.Id == subject.Id)
        )
            is { } thread
            ? $" in thread {thread.Id}"
            : "";

    private static ToolOutcome Refused(ActionRefusal reason, string? shape = null) =>
        ToolOutcome.Refused(
            reason,
            $"Refused ({KebabCase.Of(reason)}), nothing changed: {RefusalDetail.Of(reason)}{(shape is null ? "" : $" Here {shape}.")}"
        );
}
