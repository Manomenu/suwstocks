using System.Text.Json;

namespace Suwstocks.Server.Research;

internal sealed record ChatTool(string Type, ToolDefinition? Function = null, WebSearchParameters? Parameters = null)
{
    private const int ResultsPerSearch = 5;

    public static ChatTool Of(string name, string description, JsonElement parameters) =>
        new("function", new ToolDefinition(name, description, parameters));

    public static ChatTool WebSearch(int searches) =>
        new("openrouter:web_search", Parameters: new WebSearchParameters(searches, ResultsPerSearch));
}
