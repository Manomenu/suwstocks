using System.Text.Json;

namespace Suwstocks.Twins.OpenRouter;

internal sealed class OpenRouterState(string apiKey, IEnumerable<string> models)
{
    private const string NothingScripted =
        "The model twin has nothing scripted: a test scripts it with OpenRouterState.Script, the local stack with POST /openrouter/twin/script.";

    private readonly Lock gate = new();
    private readonly List<ModelTurn> script = [];
    private readonly List<ReceivedCompletion> received = [];
    private readonly List<string> searches = [];
    private int generation;

    public const decimal UsualPricePerToken = 0.0000001m;

    public const decimal SearchPrice = 0.007m;

    public const decimal PremiumPromptPerToken = 0.00000021m;

    public const decimal PremiumCompletionPerToken = 0.00000056m;

    public string ApiKey { get; } = apiKey;

    public decimal PricePerToken { get; private set; } = UsualPricePerToken;

    public void Price(decimal? perToken) => PricePerToken = perToken ?? UsualPricePerToken;

    public IReadOnlySet<string> Models { get; } = models.ToHashSet(StringComparer.Ordinal);

    public IReadOnlyList<string> Searches
    {
        get
        {
            lock (gate)
            {
                return [.. searches];
            }
        }
    }

    public int Search(JsonElement body)
    {
        lock (gate)
        {
            searches.Add(body.GetProperty("messages")[0].GetProperty("content").GetString() ?? "");
            return ++generation;
        }
    }

    public IReadOnlyList<ReceivedCompletion> Received
    {
        get
        {
            lock (gate)
            {
                return [.. received];
            }
        }
    }

    public static OpenRouterState From(OpenRouterSeed seed) => new(seed.ApiKey, seed.Models);

    public OpenRouterState Script(params ModelTurn[] turns)
    {
        lock (gate)
        {
            foreach (var turn in turns)
            {
                script.Add(turn);
            }
        }
        return this;
    }

    internal (ModelTurn Turn, int Generation) Answer(JsonElement body)
    {
        lock (gate)
        {
            received.Add(new ReceivedCompletion(body.Clone()));
            var turn = TakeScripted(body) ?? (DefaultResearch.Asks(body) ? DefaultResearch.Next(body) : ModelTurn.Says(NothingScripted));
            return (turn, ++generation);
        }
    }

    private ModelTurn? TakeScripted(JsonElement body)
    {
        var task = Task(body);
        var index = script.FindIndex(turn => turn.Company is null || Researched(task) == turn.Company);
        if (index < 0)
        {
            return null;
        }
        var turn = script[index];
        script.RemoveAt(index);
        return turn;
    }

    private static string Task(JsonElement body) =>
        body.TryGetProperty("messages", out var messages) && messages.ValueKind == JsonValueKind.Array
            ? messages
                .EnumerateArray()
                .Where(message => message.TryGetProperty("role", out var role) && role.GetString() == "user")
                .Select(message =>
                    message.TryGetProperty("content", out var content) && content.ValueKind == JsonValueKind.String
                        ? content.GetString()
                        : null
                )
                .FirstOrDefault(content => content is not null)
                ?? ""
            : "";

    private static string? Researched(string task)
    {
        var research = task.IndexOf("Research ", StringComparison.Ordinal);
        var open = research < 0 ? -1 : task.IndexOf('(', research);
        var close = open < 0 ? -1 : task.IndexOf(')', open);
        return close < 0 ? null : task[(open + 1)..close];
    }
}
