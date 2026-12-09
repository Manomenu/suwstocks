using System.Text.Json;

namespace Suwstocks.Server.Research;

internal sealed record ChatTool(string Type, ToolDefinition? Function = null, WebSearchParameters? Parameters = null)
{
    public const decimal SearchPrice = 0.007m;
    public const int MostSearchesPerReply = 3;
    private const int ProviderMostSearchesPerReply = 30;
    private const int ResultsPerSearch = 5;
    private const int TokensPerResult = 2000;

    public static ChatTool Of(string name, string description, JsonElement parameters) =>
        new("function", new ToolDefinition(name, description, parameters));

    public static bool SearchesFit(decimal left, decimal step, int finishingTurns, ModelPrice price)
    {
        var results = price.Of(ProviderMostSearchesPerReply * ResultsPerSearch * TokensPerResult, 0);
        var searching = step + (ProviderMostSearchesPerReply * SearchPrice) + results;
        return left >= searching + (finishingTurns * (step + results));
    }

    public static ChatTool WebSearch(int searches) =>
        new("openrouter:web_search", Parameters: new WebSearchParameters(searches, ResultsPerSearch));
}
