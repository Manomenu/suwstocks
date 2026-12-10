namespace Suwstocks.Server.Research;

internal sealed record ChatMessage(
    ChatRole Role,
    string? Content,
    IReadOnlyList<ToolCall>? ToolCalls = null,
    string? ToolCallId = null,
    string? Refusal = null,
    IReadOnlyList<ChatAnnotation>? Annotations = null
)
{
    public static ChatMessage System(string text) => new(ChatRole.System, text);

    public static ChatMessage User(string text) => new(ChatRole.User, text);

    public static ChatMessage ToolResult(ToolCall call, string content) => new(ChatRole.Tool, content, ToolCallId: call.Id);
}
