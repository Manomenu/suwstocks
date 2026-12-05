namespace Suwstocks.Server.Research;

internal sealed record ModelReply(ChatMessage Message, FinishReason FinishReason, TokenUsage Usage);
