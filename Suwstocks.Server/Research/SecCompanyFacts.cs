namespace Suwstocks.Server.Research;

internal sealed record SecCompanyFacts
{
    public IReadOnlyDictionary<string, IReadOnlyDictionary<string, SecConcept>> Facts { get; init; } =
        new Dictionary<string, IReadOnlyDictionary<string, SecConcept>>();
}
