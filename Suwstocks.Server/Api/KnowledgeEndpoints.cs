using Microsoft.AspNetCore.Http.HttpResults;
using Suwstocks.Ontology.Companies;
using Suwstocks.Ontology.Knowledge;
using Suwstocks.Server.Mcp;

namespace Suwstocks.Server.Api;

internal static class KnowledgeEndpoints
{
    public static readonly IReadOnlyList<ReadTool> Reads =
    [
        new(
            "company-knowledge",
            "/api/companies/{ticker}/knowledge",
            "Reads what is known about a company's fundamentals, grouped by part (revenue engines, competitors, initiatives, capital, management): every expected fact with its observations, sources and which one holds; as known at asOf when given. Null for a ticker that is not a US ticker.",
            KnowledgeAsync
        ),
        new(
            "company-events",
            "/api/companies/{ticker}/events",
            "Reads the events of a company, newest first, each with its sources and whether a primary source confirms it; as known at asOf when given. Null for a ticker that is not a US ticker.",
            EventsAsync
        ),
    ];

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
        await KnowledgeAsync(ticker, store, cancellationToken, asOf) is { } knowledge
            ? TypedResults.Ok(knowledge)
            : TypedResults.NotFound();

    private static async Task<CompanyKnowledge?> KnowledgeAsync(
        string ticker,
        KnowledgeStore store,
        CancellationToken cancellationToken,
        DateTimeOffset? asOf = null
    ) => Ticker.Parse(ticker) is { } known ? await store.KnowledgeAsync(known, asOf, cancellationToken) : null;

    private static async Task<Results<Ok<IReadOnlyList<CompanyEvent>>, NotFound>> Events(
        string ticker,
        DateTimeOffset? asOf,
        EventStore store,
        CancellationToken cancellationToken
    ) => await EventsAsync(ticker, store, cancellationToken, asOf) is { } events ? TypedResults.Ok(events) : TypedResults.NotFound();

    private static async Task<IReadOnlyList<CompanyEvent>?> EventsAsync(
        string ticker,
        EventStore store,
        CancellationToken cancellationToken,
        DateTimeOffset? asOf = null
    ) => Ticker.Parse(ticker) is { } known ? await store.EventsAsync(known, asOf, cancellationToken) : null;
}
