using Suwstocks.Ontology.Companies;
using Suwstocks.Server.Mcp;

namespace Suwstocks.Server.Api;

internal static class ResearchEndpoints
{
    public static readonly IReadOnlyList<ReadTool> Reads =
    [
        new(
            "list-research",
            "/api/research/",
            "Lists the latest research run of every company the product's researcher was asked to research: whether it is running, finished or failed (with the reason), who asked for it and when, and how many facts, events and documents it recorded.",
            List
        ),
    ];

    public static void MapResearch(this IEndpointRouteBuilder routes) => routes.MapGroup("/research").MapGet("/", List);

    private static Task<IReadOnlyList<ResearchRun>> List(ResearchStore store, CancellationToken cancellationToken) =>
        store.LatestAsync(cancellationToken);
}
