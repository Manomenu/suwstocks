using System.Text;
using System.Text.Json;
using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Companies;
using Suwstocks.Server.WorkLog;

namespace Suwstocks.Server.Research;

internal sealed class ResearchTrail(string company, long run)
{
    private int steps;
    private decimal cost;

    public WorkLine Model(DateTimeOffset asked, DateTimeOffset answered, TokenUsage? usage)
    {
        steps++;
        cost += usage?.Cost ?? 0;
        return new WorkLine(
            asked,
            Actor.Agent,
            WorkStep.ModelCall,
            Company: company,
            Run: run,
            CostUsd: usage?.Cost,
            Searches: usage?.Searches,
            Ms: MillisecondsBetween(asked, answered)
        );
    }

    public WorkLine Tool(DateTimeOffset called, DateTimeOffset answered, ToolFunction function, string result)
    {
        steps++;
        return new WorkLine(
            called,
            Actor.Agent,
            WorkStep.ToolCall,
            Tool: function.Name,
            Company: company,
            Run: run,
            Input: InputOf(function.Arguments),
            Bytes: Encoding.UTF8.GetByteCount(result),
            Ms: MillisecondsBetween(called, answered)
        );
    }

    public WorkLine Ended(DateTimeOffset at, ResearchFailure? failure) =>
        new(at, Actor.Agent, WorkStep.RunEnd, Company: company, Run: run, CostUsd: cost, Steps: steps, Failure: failure);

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
