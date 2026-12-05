using Microsoft.AspNetCore.Http.HttpResults;
using Suwstocks.Ontology.Companies;
using Suwstocks.Ontology.Knowledge;

namespace Suwstocks.Server.Api;

internal static class KnowledgeEndpoints
{
    public static void MapKnowledge(this IEndpointRouteBuilder routes)
    {
        var company = routes.MapGroup("/companies/{ticker}");
        company.MapGet("/knowledge", Knowledge);
        company.MapGet("/events", Events);
    }

    private static async Task<Results<Ok<CompanyKnowledge>, NotFound>> Knowledge(
        string ticker,
        DateTimeOffset? asOf,
        KnowledgeStore store,
        CancellationToken cancellationToken
    ) =>
        Ticker.Parse(ticker) is { } known
            ? TypedResults.Ok(await store.KnowledgeAsync(known, asOf, cancellationToken))
            : TypedResults.NotFound();

    private static async Task<Results<Ok<IReadOnlyList<CompanyEvent>>, NotFound>> Events(
        string ticker,
        DateTimeOffset? asOf,
        EventStore store,
        CancellationToken cancellationToken
    ) =>
        Ticker.Parse(ticker) is { } known
            ? TypedResults.Ok(await store.EventsAsync(known, asOf, cancellationToken))
            : TypedResults.NotFound();
}
