using System.Text.Json;

namespace Suwstocks.Twins.OpenRouter;

internal sealed class OpenRouterState(string apiKey, IEnumerable<string> models)
{
    private const string NothingScripted =
        "The model twin has nothing scripted: a test scripts it with OpenRouterState.Script, the local stack with POST /openrouter/twin/script.";

    private readonly Lock gate = new();
    private readonly Queue<ModelTurn> script = new();
    private readonly List<ReceivedCompletion> received = [];
    private int generation;

    public string ApiKey { get; } = apiKey;

    public IReadOnlySet<string> Models { get; } = models.ToHashSet(StringComparer.Ordinal);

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
                script.Enqueue(turn);
            }
        }
        return this;
    }

    internal (ModelTurn Turn, int Generation) Answer(JsonElement body)
    {
        lock (gate)
        {
            received.Add(new ReceivedCompletion(body.Clone()));
            var turn =
                script.TryDequeue(out var next) ? next
                : DefaultResearch.Asks(body) ? DefaultResearch.Next(body)
                : ModelTurn.Says(NothingScripted);
            return (turn, ++generation);
        }
    }
}
