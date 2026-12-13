using Microsoft.AspNetCore.Http.HttpResults;
using Suwstocks.Ontology.Basics;
using Suwstocks.Ontology.Companies;
using Suwstocks.Server.Mcp;

namespace Suwstocks.Server.Api;

internal static class BasicsEndpoints
{
    public static readonly IReadOnlyList<ReadTool> Reads =
    [
        new(
            "company-basics",
            "/api/companies/{ticker}/basics",
            "Reads a company's latest basics check, computed by code before any research: for each red flag backed by research (share issuance over five years), the verdict, the figures and the period it was computed from, or no data with the reason, and the previous verdict when the latest report changed it. null when the company was not checked yet.",
            CompanyAsync
        ),
        new("list-basics", "/api/basics", "Lists, for every checked company, how many red flags it has.", List),
    ];

    public static void MapBasics(this IEndpointRouteBuilder routes)
    {
        routes.MapGet("/basics", List);
        routes.MapGet("/companies/{ticker}/basics", Company);
    }

    private static Task<IReadOnlyList<BasicsSummary>> List(BasicsStore store, CancellationToken cancellationToken) =>
        store.SummariesAsync(cancellationToken);

    private static async Task<Results<Ok<CompanyBasics>, NotFound>> Company(
        string ticker,
        BasicsStore store,
        CancellationToken cancellationToken
    ) => await CompanyAsync(ticker, store, cancellationToken) is { } basics ? TypedResults.Ok(basics) : TypedResults.NotFound();

    private static async Task<CompanyBasics?> CompanyAsync(string ticker, BasicsStore store, CancellationToken cancellationToken) =>
        Ticker.Parse(ticker) is { } known ? await store.LatestAsync(known, cancellationToken) : null;
}
