using System.Text.Json;

namespace Suwstocks.Twins.Parallel;

internal sealed class ParallelState(string apiKey)
{
    private readonly Lock gate = new();
    private readonly List<string> searches = [];
    private readonly List<JsonElement> received = [];

    public string ApiKey { get; } = apiKey;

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

    internal int Search(JsonElement body, IReadOnlyList<string> queries)
    {
        lock (gate)
        {
            received.Add(body);
            searches.AddRange(queries);
            return received.Count;
        }
    }
}
