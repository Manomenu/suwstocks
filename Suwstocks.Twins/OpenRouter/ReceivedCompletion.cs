using System.Text.Json;

namespace Suwstocks.Twins.OpenRouter;

internal sealed record ReceivedCompletion(JsonElement Body)
{
    public string? Model => Body.TryGetProperty("model", out var model) ? model.GetString() : null;

    public IReadOnlyList<JsonElement> Messages => [.. Body.GetProperty("messages").EnumerateArray()];

    public string? SystemPrompt =>
        Messages.FirstOrDefault(message => message.GetProperty("role").GetString() == "system")
            is { ValueKind: JsonValueKind.Object } system
            ? system.GetProperty("content").GetString()
            : null;

    public IReadOnlyList<string> ToolNames =>
        Body.TryGetProperty("tools", out var tools)
            ? [.. tools.EnumerateArray().Select(tool => tool.GetProperty("function").GetProperty("name").GetString() ?? "")]
            : [];
}
