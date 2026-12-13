namespace Suwstocks.Ontology.Knowledge;

internal sealed record FactOwner
{
    private FactOwner(string? company, long? factor)
    {
        Company = company;
        Factor = factor;
    }

    public string? Company { get; }

    public long? Factor { get; }

    public static FactOwner OfCompany(string company) => new(company, null);

    public static FactOwner OfFactor(long factor) => new(null, factor);
}
