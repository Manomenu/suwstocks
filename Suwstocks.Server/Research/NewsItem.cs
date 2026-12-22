namespace Suwstocks.Server.Research;

internal sealed record NewsItem(DateTimeOffset PublishedAt, string Headline, string Summary, string Source, Uri Url);
