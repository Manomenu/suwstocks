using System.Text.Json;

namespace Suwstocks.Server.Research;

internal sealed record ChatTool(string Type, ToolDefinition? Function = null, WebSearchParameters? Parameters = null)
{
    public const string WebSearchType = "openrouter:web_search";

    private const int ResultsPerSearch = 5;

    public static ChatTool Of(string name, string description, JsonElement parameters) =>
        new("function", new ToolDefinition(name, description, parameters));

    public static ChatTool WebSearch(int searches) => new(WebSearchType, Parameters: new WebSearchParameters(searches, ResultsPerSearch));
}
