namespace Suwstocks.Ontology.Knowledge;

internal static class AsOf
{
    private const string Moment = "coalesce(CAST(@asOf AS timestamptz), 'infinity')";

    public static string Known(string since) => $"{since} <= {Moment}";

    public static string Holds(string since, string until) => $"{since} <= {Moment} AND ({until} IS NULL OR {until} > {Moment})";
}
