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

    public static int? WebResults(JsonElement body) =>
        body.TryGetProperty("plugins", out var plugins) && plugins.ValueKind == JsonValueKind.Array
            ? plugins
                .EnumerateArray()
                .Where(plugin => plugin.TryGetProperty("id", out var id) && id.GetString() == "web")
                .Select(plugin => plugin.TryGetProperty("max_results", out var most) ? most.GetInt32() : 5)
                .Cast<int?>()
                .FirstOrDefault()
            : null;

    public static bool SearchesWithExa(JsonElement body) =>
        body.GetProperty("plugins")
            .EnumerateArray()
            .Any(plugin => plugin.TryGetProperty("engine", out var engine) && engine.GetString() == "exa");

    private static IReadOnlyList<JsonElement> Tools(JsonElement body) =>
        body.TryGetProperty("tools", out var tools) && tools.ValueKind == JsonValueKind.Array ? [.. tools.EnumerateArray()] : [];
}
