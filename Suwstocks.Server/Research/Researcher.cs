using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.Extensions.Options;
using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Companies;
using Suwstocks.Ontology.Knowledge;
using Suwstocks.Ontology.Thesis;
using Suwstocks.Ontology.Threads;
using Suwstocks.Server.Replay;
using Suwstocks.Server.WorkLog;

namespace Suwstocks.Server.Research;

internal sealed partial class Researcher(
    IResearchModel model,
    SecClient sec,
    WebDocuments documents,
    InsiderTrades insiders,
    TiingoClient prices,
    FinnhubClient news,
    IWebSearch web,
    AlphaVantageClient calls,
    TranscriptStore transcripts,
    ActionPipeline pipeline,
    ActionRegistry registry,
    ThesisStore theses,
    EventStore events,
    ThreadStore threads,
    KnowledgeStore knowledge,
    KnowledgeSearch search,
    ResearchStore runs,
    CompanyStore companies,
    IOptions<ResearchOptions> options,
    IOptions<JsonOptions> json,
    TimeProvider clock,
    IOptions<ReplayOptions> replay,
    WorkLogStore workLog,
    ILogger<Researcher> logger
)
{
    private const int MaxSummary = 2000;
    private const int MaxLogged = 300;

    private static readonly HashSet<string> ClosingTools =
    [
        ResearchTools.RecordFact,
        ResearchTools.RecordHappening,
        ResearchTools.NoteNotFound,
        ResearchTools.Judge,
        ResearchTools.Open,
        ResearchTools.Extend,
        ResearchTools.Finish,
    ];
    private const int LookBackDays = (PriceMoves.Sessions * 7 / 5) + 30;
    private const int KnownEventDays = 7;
    private const int FirstNewsDays = 7;
    private const int MostNewsDays = 30;

    public async Task RunAsync(Ticker ticker, long run, CancellationToken cancellationToken)
    {
        var trail = new ResearchTrail(ticker.Value, run);
        var tally = new ResearchTally();
        ResearchEnd end;
        try
        {
            end = await ResearchAsync(ticker, tally, trail, cancellationToken);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            LogCrashed(ticker.Value, error);
            end = ResearchEnd.Failed(ResearchFailure.Unexpected);
        }
        if (end.Failure is { } failure)
        {
            LogFailed(ticker.Value, failure);
        }
        await FinishAsync(pipeline, registry, run, end, tally, cancellationToken);
        await workLog.WriteAsync(trail.Ended(workLog.Now, end.Failure, tally.Over()));
    }

    public static async Task FinishAsync(
        ActionPipeline pipeline,
        ActionRegistry registry,
        long run,
        ResearchEnd end,
        ResearchTally tally,
        CancellationToken cancellationToken
    )
    {
        var summary = end.Summary?.Trim() is { Length: > 0 } text ? text[..Math.Min(text.Length, MaxSummary)] : null;
        await pipeline.RunAsync(
            registry.Actions.OfType<FinishResearch>().Single(),
            Actor.Agent,
            new FinishResearchInput(
                run,
                end.Failure,
                tally.Facts,
                tally.Events,
                tally.Documents,
                summary,
                tally.News,
                end.Failure is null ? tally.Answers : [],
                tally.BackDays,
                tally.Searches,
                tally.SearchUnavailable
            ),
            cancellationToken
        );
    }

    private async Task<ResearchEnd> ResearchAsync(
        Ticker ticker,
        ResearchTally tally,
        ResearchTrail trail,
        CancellationToken cancellationToken
    )
    {
        var found = await sec.FindCompanyAsync(ticker, cancellationToken);
        if (found.Match(company => (SecCompany?)company, _ => null) is not { } company)
        {
            return ResearchEnd.Failed(ResearchFailures.Of(found.Match(_ => SecFailure.Unavailable, failure => failure)));
        }
        var serializer = json.Value.SerializerOptions;
        var thesis = await theses.ThesisAsync(ticker, cancellationToken);
        var accepted = thesis.Status as AcceptedThesis;
        var judges = accepted is not null;
        tally.BackDays = judges && await theses.LooksBackAsync(ticker, cancellationToken) ? options.Value.BackDays : null;
        var known = judges ? await knowledge.KnowledgeAsync(ticker, null, cancellationToken) : null;
        var questions = known is not null ? ResearchQuestions.Of(thesis, known) : [];
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var tools = new ResearchTools(
            company,
            sec,
            documents,
            calls,
            transcripts,
            pipeline,
            registry,
            events,
            threads,
            knowledge,
            search,
            serializer,
            options.Value,
            tally,
            questions,
            new SourceDay(today, replay.Value.Enabled),
            requiresFacts: !judges
        );
        var definitions = ResearchTools.Definitions(serializer, judges, tally.BackDays is not null);
        var since = tally.BackDays is { } days ? today.AddDays(-days) : today.AddMonths(-1);
        var collected = await insiders.CollectAsync(company, today.AddMonths(-1), today, cancellationToken);
        foreach (var trade in collected)
        {
            tally.Event(trade);
        }
        var check = judges ? await CheckPricesAsync(ticker, today, since, cancellationToken) : PriceCheck.None;
        var newsCheck = known is not null
            ? await CheckNewsAsync(company, known, today, tally.BackDays is null ? null : since, cancellationToken)
            : NewsCheck.None;
        tally.News = newsCheck.Read;
        var ontology = accepted is not null
            ? ResearchPrompt.Thesis(accepted, thesis, (await threads.ThreadsAsync(ticker, cancellationToken)).Threads)
                + await MovesAsync(ticker, since, check, cancellationToken)
                + await BackAsync(ticker, since, tally.BackDays, cancellationToken)
                + newsCheck.Prompt
                + ResearchPrompt.Questions(questions)
            : "";
        if (await companies.BudgetAsync(ticker, cancellationToken) is not { } set)
        {
            return ResearchEnd.Failed(ResearchFailure.Unexpected);
        }
        var budget = judges ? options.Value.Daily(set.Daily) : options.Value.First(set.Research);
        var thinking = options.Value.Thinking(judges ? set.Daily : set.Research);
        var task =
            ResearchPrompt.Task(company, today)
            + ResearchPrompt.Budget(budget)
            + (judges ? "" : ResearchPrompt.Required(await tools.MissingAsync([], cancellationToken)));
        tools.Saw(task + ontology);
        List<ChatMessage> conversation = judges
            ?
            [
                ChatMessage.System(
                    ResearchPrompt.System + ResearchPrompt.Judging + (tally.BackDays is null ? "" : ResearchPrompt.LookingBack)
                ),
                ChatMessage.User(task + ontology),
            ]
            : [ChatMessage.System(ResearchPrompt.System + ResearchPrompt.FirstCalls), ChatMessage.User(task)];
        var end = await TalkAsync(conversation, definitions, tools, budget, thinking, tally, trail, cancellationToken);
        if (end.Failure is not null)
        {
            return end;
        }
        if (!judges && tally.Facts + tally.Events == collected.Count && !await KnowsAnythingAsync(ticker, cancellationToken))
        {
            return ResearchEnd.Failed(ResearchFailure.NothingRecorded) with { Summary = end.Summary };
        }
        if (check.Failure is { } failure)
        {
            return ResearchEnd.Failed(ResearchFailures.Of(failure)) with { Summary = end.Summary };
        }
        if (newsCheck.Failure is { } newsFailure)
        {
            return ResearchEnd.Failed(ResearchFailures.Of(newsFailure)) with { Summary = end.Summary };
        }
        return (await UnjudgedAsync(ticker, check.Moves, cancellationToken)).Count > 0
            ? ResearchEnd.Failed(ResearchFailure.MoveNotJudged) with
            {
                Summary = end.Summary,
            }
            : end;
    }

    private async Task<NewsCheck> CheckNewsAsync(
        SecCompany company,
        CompanyKnowledge known,
        DateOnly today,
        DateOnly? backSince,
        CancellationToken cancellationToken
    )
    {
        var since = backSince ?? await NewsSinceAsync(company, today, cancellationToken);
        List<(string Ticker, string Name)> about =
        [
            (company.Ticker.Value, company.Name),
            .. ResearchQuestions.Competitors(known).Select(rival => (rival.Company.Ticker, rival.Company.Name)),
        ];
        List<NewsAbout> found = [];
        foreach (var (ticker, name) in about)
        {
            var reply = await news.CompanyNewsAsync(ticker, since, today, cancellationToken);
            if (reply.Match(_ => (NewsFailure?)null, failure => failure) is { } failure)
            {
                return new NewsCheck("", found.Sum(one => one.Items.Count), failure);
            }
            found.Add(new NewsAbout(ticker, name, reply.Match(items => items, _ => [])));
        }
        return new NewsCheck(ResearchPrompt.News(since, found), found.Sum(one => one.Items.Count), null);
    }

    private async Task<DateOnly> NewsSinceAsync(SecCompany company, DateOnly today, CancellationToken cancellationToken)
    {
        var checkedAt = (await runs.FollowedAsync(cancellationToken)).FirstOrDefault(one => one.Ticker == company.Ticker.Value)?.CheckedAt;
        var since = checkedAt is { } last ? DateOnly.FromDateTime(last.UtcDateTime).AddDays(-1) : today.AddDays(-FirstNewsDays);
        return since < today.AddDays(-MostNewsDays) ? today.AddDays(-MostNewsDays) : since;
    }

    private async Task<PriceCheck> CheckPricesAsync(Ticker ticker, DateOnly today, DateOnly since, CancellationToken cancellationToken)
    {
        var from = since.AddDays(-LookBackDays);
        var company = await prices.DailyAsync(ticker.Value, from, today, cancellationToken);
        var market = await prices.DailyAsync(TiingoClient.Market, from, today, cancellationToken);
        var failure = company.Match(_ => (PriceFailure?)null, failed => failed) ?? market.Match(_ => (PriceFailure?)null, failed => failed);
        if (failure is not null)
        {
            return new PriceCheck([], failure);
        }
        var moves = PriceMoves.Unusual(company.Match(closes => closes, _ => []), market.Match(closes => closes, _ => []), since);
        return new PriceCheck(await UnjudgedAsync(ticker, moves, cancellationToken), null);
    }

    private async Task<IReadOnlyList<PriceMove>> UnjudgedAsync(
        Ticker ticker,
        IReadOnlyList<PriceMove> moves,
        CancellationToken cancellationToken
    )
    {
        var judged = (await threads.ThreadsAsync(ticker, cancellationToken)).Verdicts.Select(verdict => verdict.Event).ToHashSet();
        var judgedDays = (await events.EventsAsync(ticker, null, cancellationToken))
            .Where(@event => @event.Kind == EventKind.PriceMove && judged.Contains(@event.Id))
            .Select(@event => @event.OccurredOn)
            .ToHashSet();
        return [.. moves.Where(move => !judgedDays.Contains(move.Day))];
    }

    private async Task<string> BackAsync(Ticker ticker, DateOnly since, int? days, CancellationToken cancellationToken)
    {
        if (days is not { } back)
        {
            return "";
        }
        var judged = (await threads.ThreadsAsync(ticker, cancellationToken)).Verdicts.Select(verdict => verdict.Event).ToHashSet();
        var unjudged = (await events.EventsAsync(ticker, null, cancellationToken)).Where(@event =>
            @event.Kind != EventKind.PriceMove && @event.MergedAt is null && @event.OccurredOn >= since && !judged.Contains(@event.Id)
        );
        return ResearchPrompt.Back(back, since, [.. unjudged]);
    }

    private async Task<string> MovesAsync(Ticker ticker, DateOnly since, PriceCheck check, CancellationToken cancellationToken)
    {
        if (check.Moves.Count == 0)
        {
            return "";
        }
        var known = await events.EventsAsync(ticker, null, cancellationToken);
        var recorded = known.Where(@event => @event.Kind == EventKind.PriceMove).ToLookup(@event => @event.OccurredOn, @event => @event.Id);
        return ResearchPrompt.Moves(
            [
                .. check.Moves.Select(move => new MoveToJudge(
                    move,
                    prices.PricesAddress(ticker.Value, move.Day, move.Day),
                    string.Create(CultureInfo.InvariantCulture, $"Tiingo: {ticker.Value}, {TiingoClient.Market}, {move.Day:yyyy-MM-dd}"),
                    recorded[move.Day].Cast<long?>().FirstOrDefault()
                )),
            ],
            [.. known.Where(@event => @event.Kind != EventKind.PriceMove && @event.OccurredOn >= since.AddDays(-KnownEventDays))]
        );
    }

    private static bool WritesCalls(string? content) =>
        content is not null && CallMarkup.Any(mark => content.Contains(mark, StringComparison.OrdinalIgnoreCase));

    private static readonly string[] CallMarkup = ["<｜", "<|", "<invoke", "<tool_call", "<function"];

    private async Task<ResearchEnd> TalkAsync(
        List<ChatMessage> conversation,
        IReadOnlyList<ChatTool> definitions,
        ResearchTools tools,
        decimal budget,
        ModelThinking thinking,
        ResearchTally tally,
        ResearchTrail trail,
        CancellationToken cancellationToken
    )
    {
        var phase = ResearchPhase.Working;
        var started = workLog.Now;
        var tokens = 0;
        tally.Budget = budget;
        for (var turn = 1; ; turn++)
        {
            var next = ResearchPhases.Next(phase, tally.Closing);
            if (next != phase && next == ResearchPhase.Finishing)
            {
                conversation.Add(ChatMessage.User(ResearchPrompt.Over(tally.Spent, budget)));
                conversation.Add(ChatMessage.Closing());
            }
            phase = next;
            if (phase == ResearchPhase.Closed)
            {
                break;
            }
            var onlyFinishing = ResearchPhases.OnlyFinishing(phase);
            var asked = workLog.Now;
            var reply = await model.CompleteAsync(
                conversation,
                definitions,
                onlyFinishing ? ClosingTools : null,
                phase == ResearchPhase.LastTurn ? ResearchTools.Finish : null,
                thinking,
                cancellationToken
            );
            var replied = reply.Match(answer => (ModelReply?)answer, _ => null);
            var paid = reply.Match(answer => answer.Usage, refusal => refusal.Paid);
            await workLog.WriteAsync(trail.Model(asked, workLog.Now, paid, tally.Step(paid?.Cost)));
            foreach (var ran in replied?.Scripts ?? [])
            {
                await workLog.WriteAsync(trail.Script(asked, ran));
            }
            if (replied is not { } answer)
            {
                tally.Spent += paid?.Cost ?? 0;
                tally.Searches += paid?.Searches ?? 0;
                return ResearchEnd.Failed(ResearchFailures.Of(reply.Match(_ => ModelFailure.Unavailable, refusal => refusal.Failure)));
            }
            if (answer.Usage.Cost is not { } cost || cost <= 0)
            {
                LogNoCost(turn);
                return ResearchEnd.Failed(ResearchFailure.ModelUnavailable);
            }
            tally.Spent += cost;
            tally.Searches += answer.Usage.Searches;
            tokens += answer.Usage.PromptTokens + answer.Usage.CompletionTokens;
            LogTurn(turn, answer.FinishReason, answer.Usage.PromptTokens, answer.Usage.CompletionTokens, cost, tally.Spent, budget);
            if (answer.FinishReason == FinishReason.ContentFilter)
            {
                return ResearchEnd.Failed(ResearchFailure.ModelRefused);
            }
            conversation.Add(answer.Message);
            if (answer.Message.ToolCalls is not [_, ..] && answer.FinishReason == FinishReason.Length)
            {
                conversation.Add(ChatMessage.User(ResearchPrompt.CutOff));
                continue;
            }
            if (answer.Message.ToolCalls is not [_, ..] && WritesCalls(answer.Message.Content))
            {
                conversation.Add(ChatMessage.User(ResearchPrompt.CallsAsText));
                continue;
            }
            if (answer.Message.ToolCalls is not [_, ..] calls)
            {
                var finished = await tools.FinishedAsync(new FinishArguments(answer.Message.Content), cancellationToken);
                if (finished.End is { } ended)
                {
                    return ended;
                }
                conversation.Add(ChatMessage.User(finished.Result));
                continue;
            }
            foreach (var call in calls)
            {
                var called = workLog.Now;
                var outcome =
                    call.Function.Name == ResearchTools.WebSearch ? await SearchedAsync(call, tally, trail, cancellationToken)
                    : tally.Closing && !ClosingTools.Contains(call.Function.Name)
                        ? ToolOutcome.Refused(ResearchRefusal.BudgetSpent, ResearchPrompt.FinishOnly)
                    : await tools.CallAsync(call, cancellationToken);
                await workLog.WriteAsync(trail.Tool(called, workLog.Now, call.Function, outcome, call.Script));
                if (logger.IsEnabled(LogLevel.Information))
                {
                    var arguments = Clipped(call.Function.Arguments);
                    var got = Clipped(outcome.Result);
                    LogCall(turn, call.Function.Name, arguments, got);
                }
                if (outcome.End is { } end)
                {
                    return end;
                }
                tools.Saw(outcome.Result);
                conversation.Add(ChatMessage.ToolResult(call, outcome.Result, outcome.Shown));
            }
            conversation.Add(
                ChatMessage.User(
                    ResearchPrompt.Turn(
                        turn,
                        answer.Usage.PromptTokens + answer.Usage.CompletionTokens,
                        tokens,
                        tally.Spent,
                        budget,
                        workLog.Now - started
                    )
                )
            );
        }
        return tools.Closed();
    }

    private async Task<ToolOutcome> SearchedAsync(
        ToolCall call,
        ResearchTally tally,
        ResearchTrail trail,
        CancellationToken cancellationToken
    )
    {
        if (QueryOf(call) is not { Length: > 0 } query)
        {
            return ToolOutcome.Refused(ResearchRefusal.QueryMissing, ResearchPrompt.NoQuery);
        }
        if (tally.Closing)
        {
            return ToolOutcome.Refused(ResearchRefusal.BudgetSpent, ResearchPrompt.SearchOverBudget);
        }
        if (tally.SearchUnavailable)
        {
            return ToolOutcome.Refused(ResearchRefusal.SearchUnavailable, ResearchPrompt.SearchUnavailable);
        }
        var asked = workLog.Now;
        var reply = await web.SearchAsync(
            query,
            replay.Value.Enabled ? DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime) : null,
            cancellationToken
        );
        if (reply.Match(answer => (WebSearchFound?)answer, _ => null) is not { } found)
        {
            tally.SearchUnavailable = true;
            LogSearchUnavailable(query, reply.Match(_ => SearchFailure.Unavailable, failure => failure));
            return ToolOutcome.Refused(ResearchRefusal.SearchUnavailable, ResearchPrompt.SearchUnavailable);
        }
        await workLog.WriteAsync(trail.Search(asked, workLog.Now, found.Cost));
        tally.Spent += found.Cost;
        tally.Searches++;
        LogSearch(query, found.Pages.Count, found.Cost);
        return ToolOutcome.Answer(JsonSerializer.Serialize(found.Pages, json.Value.SerializerOptions));
    }

    private string? QueryOf(ToolCall call)
    {
        try
        {
            return JsonSerializer.Deserialize<WebSearchArguments>(call.Function.Arguments, json.Value.SerializerOptions)?.Query?.Trim();
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private async Task<bool> KnowsAnythingAsync(Ticker ticker, CancellationToken cancellationToken) =>
        Known(await knowledge.KnowledgeAsync(ticker, null, cancellationToken))
        || (await events.EventsAsync(ticker, null, cancellationToken)).Any(@event => !@event.Kind.CollectedByCode());

    private static bool Known(CompanyKnowledge known) =>
        known
            .RevenueEngines.Concat(known.Competitors)
            .Concat(known.Initiatives)
            .SelectMany(fundamental => fundamental.Slots)
            .Concat(known.Capital)
            .Concat(known.Management)
            .Any(slot => slot.Observations.Count > 0);

    private static string Clipped(string text) => text[..Math.Min(text.Length, MaxLogged)];

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Research turn {Turn}: {Finish}, {Prompt} prompt tokens, {Completion} completion tokens, {Cost} dollars, {Spent} of {Budget} dollars spent"
    )]
    private partial void LogTurn(int turn, FinishReason finish, int prompt, int completion, decimal cost, decimal spent, decimal budget);

    [LoggerMessage(
        Level = LogLevel.Error,
        Message = "Research turn {Turn}: the model sent no cost or a cost of zero, so the budget cannot be kept"
    )]
    private partial void LogNoCost(int turn);

    [LoggerMessage(Level = LogLevel.Information, Message = "Searched the web for {Query}: {Pages} pages, {Cost} dollars")]
    private partial void LogSearch(string query, int pages, decimal cost);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "The web search for {Query} failed as {Failure}: the research goes on without web search"
    )]
    private partial void LogSearchUnavailable(string query, SearchFailure failure);

    [LoggerMessage(Level = LogLevel.Information, Message = "Research turn {Turn} called {Tool} with {Arguments}: {Result}")]
    private partial void LogCall(int turn, string tool, string arguments, string result);

    [LoggerMessage(Level = LogLevel.Error, Message = "The research of {Ticker} stopped on an unexpected error")]
    private partial void LogCrashed(string ticker, Exception error);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The research of {Ticker} failed as {Failure}")]
    private partial void LogFailed(string ticker, ResearchFailure failure);
}
