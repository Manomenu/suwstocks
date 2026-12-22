namespace Suwstocks.Server.Research;

internal sealed record FinnhubRow(long Datetime, string? Headline, string? Summary, string? Source, string? Url);
