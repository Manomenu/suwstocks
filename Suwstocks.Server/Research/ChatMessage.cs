using System.Text.Json;
using System.Text.Json.Serialization;

namespace Suwstocks.Server.Research;

internal sealed record ChatMessage(
    ChatRole Role,
    string? Content,
    IReadOnlyList<ToolCall>? ToolCalls = null,
    string? ToolCallId = null,
    string? Refusal = null
)
{
    [JsonIgnore]
    public JsonElement? Native { get; init; }

    [JsonIgnore]
    public Shown? Shown { get; init; }

    [JsonIgnore]
    public string? Container { get; init; }

    public static ChatMessage System(string text) => new(ChatRole.System, text);

    public static ChatMessage Closing() => new(ChatRole.Closing, null);

    public static ChatMessage User(string text) => new(ChatRole.User, text);

    public static ChatMessage ToolResult(ToolCall call, string content, Shown? shown = null) =>
        new(ChatRole.Tool, content, ToolCallId: call.Id) { Shown = shown };
}
