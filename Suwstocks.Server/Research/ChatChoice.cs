namespace Suwstocks.Server.Research;

internal sealed record ChatChoice(ChatMessage? Message, string? FinishReason, ChatError? Error);
