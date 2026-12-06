namespace Suwstocks.Server.Research;

internal sealed record TokenUsage(
    int PromptTokens,
    int CompletionTokens,
    int TotalTokens,
    decimal? Cost,
    ServerToolUse? ServerToolUseDetails = null
)
{
    public int Searches => ServerToolUseDetails?.WebSearchRequests ?? 0;
}
