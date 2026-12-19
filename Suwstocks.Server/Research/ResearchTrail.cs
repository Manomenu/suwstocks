using System.Text;
using System.Text.Json;
using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Companies;
using Suwstocks.Server.WorkLog;

namespace Suwstocks.Server.Research;

internal sealed class ResearchTrail(string company, long run)
{
    public WorkLine Model(DateTimeOffset asked, DateTimeOffset answered, TokenUsage? usage, CostWarning? warning = null)
    {
        return new WorkLine(
            asked,
            Actor.Agent,
            WorkStep.ModelCall,
            Company: company,
            Run: run,
            CostUsd: usage?.Cost,
            Searches: usage?.Searches,
            Ms: MillisecondsBetween(asked, answered),
            Warning: warning
        );
    }

    public WorkLine Search(DateTimeOffset asked, DateTimeOffset answered, decimal cost) =>
        new(
            asked,
            Actor.Agent,
            WorkStep.ModelCall,
            Company: company,
            Run: run,
            CostUsd: cost,
            Searches: 1,
            Ms: MillisecondsBetween(asked, answered)
        );

    public WorkLine Tool(DateTimeOffset called, DateTimeOffset answered, ToolFunction function, ToolOutcome outcome, string? script)
    {
        return new WorkLine(
            called,
            Actor.Agent,
            WorkStep.ToolCall,
            Tool: function.Name,
            Company: company,
            Run: run,
            Input: outcome.Journal is null ? InputOf(function.Arguments) : null,
            Script: script,
            Bytes: Encoding.UTF8.GetByteCount(outcome.Result),
            Refusal: outcome.Refusal,
            Journal: outcome.Journal,
            Ms: MillisecondsBetween(called, answered)
        );
    }

    public WorkLine Script(DateTimeOffset at, RanScript ran) =>
        new(at, Actor.Agent, WorkStep.Script, Tool: ran.Tool, Company: company, Run: run, Input: ran.Input, Script: ran.Id);

    public WorkLine Ended(DateTimeOffset at, ResearchFailure? failure, BudgetOver over) =>
        new(
            at,
            Actor.Agent,
            WorkStep.RunEnd,
            Company: company,
            Run: run,
            Failure: failure,
            OverBudgetUsd: over.Usd,
            OverBudgetPercent: over.Percent
        );

    private static long MillisecondsBetween(DateTimeOffset from, DateTimeOffset to) => (long)(to - from).TotalMilliseconds;

    private static JsonElement? InputOf(string arguments)
    {
        try
        {
            return JsonSerializer.Deserialize<JsonElement>(arguments);
        }
        catch (JsonException)
        {
            return JsonSerializer.SerializeToElement(arguments);
        }
    }
}
