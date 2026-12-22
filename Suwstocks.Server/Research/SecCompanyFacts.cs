namespace Suwstocks.Server.Research;

internal sealed record SecCompanyFacts(
    int Cik,
    string EntityName,
    IReadOnlyDictionary<string, IReadOnlyDictionary<string, SecConcept>> Facts
);
