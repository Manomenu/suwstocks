namespace Suwstocks.Twins.Finnhub;

internal sealed record TwinNews(string Symbol, int DaysAgo, string Headline, string Summary, string Source);
