using System.Text.Json;
using Suwstocks.Twins.OpenRouter;

namespace Suwstocks.Twins.Anthropic;

internal sealed class AnthropicState(string apiKey, IEnumerable<string> models)
{
    private const string NothingScripted =
        "The Claude API twin has nothing scripted: a test scripts it with AnthropicState.Script, the local stack with POST /anthropic/twin/script.";

    private readonly Lock gate = new();
    private readonly List<ModelTurn> script = [];
    private readonly List<JsonElement> received = [];
    private int generation;

    public string ApiKey { get; } = apiKey;

    public IReadOnlySet<string> Models { get; } = models.ToHashSet(StringComparer.Ordinal);

    public IReadOnlyList<JsonElement> Received
    {
        get
        {
            lock (gate)
            {
                return [.. received];
            }
        }
    }

    public static AnthropicState From(AnthropicSeed seed) => new(seed.ApiKey, seed.Models);

    public AnthropicState Script(params ModelTurn[] turns)
    {
        lock (gate)
        {
            script.AddRange(turns);
        }
        return this;
    }

    internal (ModelTurn Turn, int Generation) Answer(JsonElement body)
    {
        lock (gate)
        {
            received.Add(body.Clone());
            var researched = Researched(FirstAsked(body));
            var index = script.FindIndex(turn => turn.Company is null || turn.Company == researched);
            var turn = index < 0 ? ModelTurn.Says(NothingScripted) : script[index];
            if (index >= 0)
            {
                script.RemoveAt(index);
            }
            return (turn, ++generation);
        }
    }

    private static string FirstAsked(JsonElement body)
    {
        var user = body.GetProperty("messages")
            .EnumerateArray()
            .FirstOrDefault(message => message.GetProperty("role").GetString() == "user");
        if (user.ValueKind != JsonValueKind.Object)
        {
            return "";
        }
        var content = user.GetProperty("content");
        return content.ValueKind == JsonValueKind.String
            ? content.GetString() ?? ""
            : string.Concat(
                content
                    .EnumerateArray()
                    .Where(block => block.GetProperty("type").GetString() == "text")
                    .Select(block => block.GetProperty("text").GetString())
            );
    }

    private static string? Researched(string task)
    {
        var research = task.IndexOf("Research ", StringComparison.Ordinal);
        var open = research < 0 ? -1 : task.IndexOf('(', research);
        var close = open < 0 ? -1 : task.IndexOf(')', open);
        return close < 0 ? null : task[(open + 1)..close];
    }
}
