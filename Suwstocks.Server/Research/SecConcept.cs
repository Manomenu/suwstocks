namespace Suwstocks.Server.Research;

internal sealed record SecConcept(string? Label, string? Description, IReadOnlyDictionary<string, IReadOnlyList<SecFact>> Units);
