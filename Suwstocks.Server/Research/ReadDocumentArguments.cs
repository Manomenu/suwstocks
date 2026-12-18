namespace Suwstocks.Server.Research;

internal sealed record ReadDocumentArguments(string? Url, int Offset = 0, string? Find = null, int? Length = null);
