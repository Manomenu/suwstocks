namespace Suwstocks.Server.Research;

internal sealed record MoveToJudge(PriceMove Move, Uri Source, string SourceTitle, long? Event);
