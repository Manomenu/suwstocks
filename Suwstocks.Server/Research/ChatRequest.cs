namespace Suwstocks.Server.Research;

internal sealed record ChatRequest(
    string Model,
    IReadOnlyList<ChatMessage> Messages,
    IReadOnlyList<ChatTool>? Tools,
    ToolChoice? ToolChoice,
    int MaxCompletionTokens,
    ProviderPreferences? Provider,
    IReadOnlyList<ChatPlugin>? Plugins = null
);
