namespace Suwstocks.Server.Research;

internal sealed record ReadFactsArguments(IReadOnlyList<string>? Concepts = null, int Offset = 0, int? Length = null);
