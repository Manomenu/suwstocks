using System.Text.Json;

namespace Suwstocks.Twins.OpenRouter;

internal static class OfferedTools
{
    public static IReadOnlyList<string> Names(JsonElement body) =>
        [
            .. Tools(body)
                .Where(tool => tool.TryGetProperty("function", out _))
                .Select(tool => tool.GetProperty("function").GetProperty("name").GetString() ?? ""),
        ];

    private static IReadOnlyList<JsonElement> Tools(JsonElement body) =>
        body.TryGetProperty("tools", out var tools) && tools.ValueKind == JsonValueKind.Array ? [.. tools.EnumerateArray()] : [];
}
