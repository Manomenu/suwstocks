using System.Text.Json;

namespace Suwstocks.Twins.OpenRouter;

internal static class OfferedTools
{
    public const string WebSearch = "openrouter:web_search";

    public static IReadOnlyList<string> Names(JsonElement body) =>
        body.TryGetProperty("tools", out var tools) && tools.ValueKind == JsonValueKind.Array
            ?
            [
                .. tools
                    .EnumerateArray()
                    .Where(tool => tool.TryGetProperty("function", out _))
                    .Select(tool => tool.GetProperty("function").GetProperty("name").GetString() ?? ""),
            ]
            : [];

    public static int Searches(JsonElement body) =>
        body.TryGetProperty("tools", out var tools) && tools.ValueKind == JsonValueKind.Array
            ? tools
                .EnumerateArray()
                .Where(tool => tool.TryGetProperty("type", out var type) && type.GetString() == WebSearch)
                .Select(tool =>
                    tool.TryGetProperty("parameters", out var parameters) && parameters.TryGetProperty("max_uses", out var uses)
                        ? uses.GetInt32()
                        : 0
                )
                .FirstOrDefault()
            : 0;
}
