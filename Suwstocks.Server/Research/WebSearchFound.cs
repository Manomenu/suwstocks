namespace Suwstocks.Server.Research;

internal sealed record WebSearchFound(string Summary, IReadOnlyList<FoundPage> Pages, TokenUsage Usage);
