using Suwstocks.Server.Mcp;
using Suwstocks.Server.Research;

namespace Suwstocks.Server.Api;

internal static class ListedCompanyEndpoints
{
    public static readonly IReadOnlyList<ReadTool> Reads =
    [
        new(
            "search-listed-companies",
            "/api/listed-companies/",
            "Searches the companies listed in the USA by the letters of a ticker or a name, whether or not they are in the ontology: the exact ticker first, then tickers and names that start with the letters, then those that contain them; at most eight, empty when nothing is typed or the list cannot be read now.",
            Search
        ),
    ];

    public static void MapListedCompanies(this IEndpointRouteBuilder routes) => routes.MapGroup("/listed-companies").MapGet("/", Search);

    private static Task<IReadOnlyList<ListedCompany>> Search(
        ListedCompanies listed,
        CancellationToken cancellationToken,
        string? query = null
    ) => listed.SearchAsync(query ?? "", cancellationToken);
}
