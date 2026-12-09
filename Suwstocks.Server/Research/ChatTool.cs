using System.Text.Json;

namespace Suwstocks.Server.Research;

internal sealed record ChatTool(string Type, ToolDefinition? Function = null)
{
    public static ChatTool Of(string name, string description, JsonElement parameters) =>
        new("function", new ToolDefinition(name, description, parameters));
}
