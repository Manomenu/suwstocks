using System.Text.Json;

namespace Suwstocks.Twins.Perplexity;

internal sealed class PerplexityState(string apiKey)
{
    public const int TimeMachineRequests = 50;

    private readonly Lock gate = new();
    private readonly List<string> searches = [];
    private readonly List<JsonElement> received = [];
    private int timeMachineUsed;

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

    internal bool TakeTimeMachineRequest()
    {
        lock (gate)
        {
            if (timeMachineUsed >= TimeMachineRequests)
            {
                return false;
            }
            timeMachineUsed++;
            return true;
        }
    }
}
