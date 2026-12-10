namespace Suwstocks.Server.Research;

internal sealed record WebSearchFound(IReadOnlyList<FoundPage> Pages, TokenUsage Usage);
