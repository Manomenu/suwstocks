namespace Suwstocks.Server.Research;

internal sealed record TokenUsage(int PromptTokens, int CompletionTokens, int TotalTokens, decimal? Cost, int Searches = 0);
