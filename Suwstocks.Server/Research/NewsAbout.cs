namespace Suwstocks.Server.Research;

internal sealed record NewsAbout(string Ticker, string Name, IReadOnlyList<NewsItem> Items);
