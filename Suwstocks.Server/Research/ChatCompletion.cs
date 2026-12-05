namespace Suwstocks.Server.Research;

internal sealed record ChatCompletion(IReadOnlyList<ChatChoice>? Choices, TokenUsage? Usage, ChatError? Error);
