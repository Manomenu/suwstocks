using System.Text.Json;

namespace Suwstocks.Server.Research;

internal sealed record ChatTool(string Type, ToolDefinition? Function = null, WebSearchParameters? Parameters = null)
{
    public const decimal SearchPrice = 0.007m;
    public const int MostSearchesPerReply = 3;
    private const int WorstSearchesPerSearchAsked = 2;
    private const int ResultsPerSearch = 5;

    public static ChatTool Of(string name, string description, JsonElement parameters) =>
        new("function", new ToolDefinition(name, description, parameters));

    public static int SearchesPaidFor(decimal left, decimal costliestStep, int finishingTurns) =>
        (int)
            Math.Clamp(
                Math.Floor(((left / (finishingTurns + 1)) - costliestStep) / (SearchPrice * WorstSearchesPerSearchAsked)),
                0,
                MostSearchesPerReply
            );

    public static ChatTool WebSearch(int searches) =>
        new("openrouter:web_search", Parameters: new WebSearchParameters(searches, ResultsPerSearch));
}
