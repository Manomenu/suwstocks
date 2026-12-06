using Microsoft.AspNetCore.Http.Json;
using Microsoft.Extensions.Options;
using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Companies;
using Suwstocks.Ontology.Knowledge;
using Suwstocks.Ontology.Thesis;
using Suwstocks.Ontology.Threads;

namespace Suwstocks.Server.Research;

internal sealed partial class Researcher(
    OpenRouterClient model,
    SecClient sec,
    ActionPipeline pipeline,
    ActionRegistry registry,
    ThesisStore theses,
    EventStore events,
    ThreadStore threads,
    IOptions<ResearchOptions> options,
    IOptions<JsonOptions> json,
    TimeProvider clock,
    ILogger<Researcher> logger
)
{
    private const int MaxSummary = 2000;

    public async Task RunAsync(Ticker ticker, long run, CancellationToken cancellationToken)
    {
        var tally = new ResearchTally();
        ResearchEnd end;
        try
        {
            end = await ResearchAsync(ticker, tally, cancellationToken);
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
            new FinishResearchInput(run, end.Failure, tally.Facts, tally.Events, tally.Documents, summary),
            cancellationToken
        );
    }

    private async Task<ResearchEnd> ResearchAsync(Ticker ticker, ResearchTally tally, CancellationToken cancellationToken)
    {
        var found = await sec.FindCompanyAsync(ticker, cancellationToken);
        if (found.Match(company => (SecCompany?)company, _ => null) is not { } company)
        {
            return ResearchEnd.Failed(ResearchFailures.Of(found.Match(_ => SecFailure.Unavailable, failure => failure)));
        }
        var serializer = json.Value.SerializerOptions;
        var thesis = await theses.ThesisAsync(ticker, cancellationToken);
        var judges = thesis.Sentence is not null;
        var tools = new ResearchTools(company, sec, pipeline, registry, events, threads, serializer, options.Value, tally);
        var definitions = ResearchTools.Definitions(serializer, judges);
        var task = ResearchPrompt.Task(company, DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime));
        List<ChatMessage> conversation = judges
            ?
            [
                ChatMessage.System(ResearchPrompt.System + ResearchPrompt.Judging),
                ChatMessage.User(task + ResearchPrompt.Thesis(thesis, (await threads.ThreadsAsync(ticker, cancellationToken)).Threads)),
            ]
            : [ChatMessage.System(ResearchPrompt.System), ChatMessage.User(task)];
        for (var turn = 0; turn < options.Value.MaxTurns; turn++)
        {
            var reply = await model.CompleteAsync(conversation, definitions, cancellationToken);
            if (reply.Match(answer => (ModelReply?)answer, _ => null) is not { } answer)
            {
                return ResearchEnd.Failed(ResearchFailures.Of(reply.Match(_ => ModelFailure.Unavailable, failure => failure)));
            }
            if (answer.FinishReason == FinishReason.ContentFilter)
            {
                return ResearchEnd.Failed(ResearchFailure.ModelRefused);
            }
            conversation.Add(answer.Message);
            if (answer.Message.ToolCalls is not [_, ..] calls)
            {
                return ResearchEnd.Finished(answer.Message.Content);
            }
            foreach (var call in calls)
            {
                var outcome = await tools.CallAsync(call, cancellationToken);
                if (outcome.End is { } end)
                {
                    return end;
                }
                conversation.Add(ChatMessage.ToolResult(call, outcome.Result));
            }
        }
        return ResearchEnd.Failed(ResearchFailure.TurnLimit);
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "The research of {Ticker} stopped on an unexpected error")]
    private partial void LogCrashed(string ticker, Exception error);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The research of {Ticker} failed as {Failure}")]
    private partial void LogFailed(string ticker, ResearchFailure failure);
}
