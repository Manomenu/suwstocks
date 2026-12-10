namespace Suwstocks.Server.Research;

internal sealed record ProviderPreferences(string Sort, bool RequireParameters)
{
    public static readonly ProviderPreferences CheapestFirst = new("price", true);
}
