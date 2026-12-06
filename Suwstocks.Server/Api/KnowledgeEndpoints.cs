using System.Globalization;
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
            "Reads what is known about a company's fundamentals, grouped by part (revenue engines, competitors, initiatives, capital, management): every expected fact with its observations, sources and which one holds; as known at asOf when given (an ISO 8601 moment; without an offset it is UTC). Null for a ticker that is not a US ticker.",
            KnowledgeReadAsync
        ),
        new(
            "company-events",
            "/api/companies/{ticker}/events",
            "Reads the events of a company, newest first, each with its sources and whether a primary source confirms it: the current ones, and the ones merged into another with when they were merged; as known at asOf when given (an ISO 8601 moment; without an offset it is UTC). Null for a ticker that is not a US ticker.",
            EventsReadAsync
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

    private static Task<CompanyKnowledge?> KnowledgeReadAsync(
        string ticker,
        KnowledgeStore store,
        CancellationToken cancellationToken,
        string? asOf = null
    ) => KnowledgeAsync(ticker, store, cancellationToken, MomentOf(asOf));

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

    private static Task<IReadOnlyList<CompanyEvent>?> EventsReadAsync(
        string ticker,
        EventStore store,
        CancellationToken cancellationToken,
        string? asOf = null
    ) => EventsAsync(ticker, store, cancellationToken, MomentOf(asOf));

    private static DateTimeOffset? MomentOf(string? asOf) =>
        asOf is null ? null
        : DateTimeOffset.TryParse(asOf, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var moment) ? moment
        : throw new ArgumentException($"asOf \"{asOf}\" is not an ISO 8601 moment, such as 2025-10-28T12:00:00Z.", nameof(asOf));
}
