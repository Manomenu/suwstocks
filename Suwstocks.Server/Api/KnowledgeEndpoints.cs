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
        new(
            "company-relations",
            "/api/companies/{ticker}/relations",
            "Reads the relation facts that point at a company: a fact about two companies (a competitor's strength or weakness) is stored once, between them, in neither company's own knowledge; each comes with the company that recorded it, its observations, sources and which one holds, known even before the company itself is researched. Nothing of the other companies' own knowledge. Null for a ticker that is not a US ticker.",
            RelationsReadAsync
        ),
        new(
            "search-knowledge",
            "/api/knowledge/search",
            "Searches the facts and events of every company by their words, a word's other forms included (chmura finds chmury): the best matches first, at most 20 facts and 20 events, each fact with its company, what it is about, its observations and sources, each event with its company and sources.",
            SearchReadAsync
        ),
        new(
            "company-transcript",
            "/api/companies/{ticker}/transcripts/{quarter}",
            "Reads the app's own copy of a company's earnings call of one fiscal quarter (such as 2026Q3), every statement in the order of the call with its number, speaker, role and words; a source of kind transcript points at one of them by its number (#statement-n). Null when the app has no copy of that call or the ticker is not a US ticker.",
            TranscriptReadAsync
        ),
        new(
            "company-consensus",
            "/api/companies/{ticker}/consensus/{day}",
            "Reads the app's own copy of the analysts' consensus of a company as the researcher read it on one day (YYYY-MM-DD): for each fiscal year and quarter, revenue and earnings per share (average, lowest, highest, how many analysts), for earnings per share the average 7, 30, 60 and 90 days before and the revisions up and down over 7 and 30 days; a source of kind consensus points at it. Null when the app has no copy of that day or the ticker is not a US ticker.",
            ConsensusReadAsync
        ),
    ];

    public static void MapKnowledge(this IEndpointRouteBuilder routes)
    {
        var company = routes.MapGroup("/companies/{ticker}");
        company.MapGet("/knowledge", Knowledge);
        company.MapGet("/events", Events);
        company.MapGet("/relations", Relations);
        company.MapGet("/transcripts/{quarter}", TranscriptOf);
        company.MapGet("/consensus/{day}", ConsensusOf);
        routes.MapGet("/knowledge/search", Search);
    }

    private static async Task<Results<Ok<Transcript>, NotFound>> TranscriptOf(
        string ticker,
        string quarter,
        TranscriptStore store,
        CancellationToken cancellationToken
    ) =>
        await TranscriptReadAsync(ticker, quarter, store, cancellationToken) is { } transcript
            ? TypedResults.Ok(transcript)
            : TypedResults.NotFound();

    private static async Task<Transcript?> TranscriptReadAsync(
        string ticker,
        string quarter,
        TranscriptStore store,
        CancellationToken cancellationToken
    ) => Ticker.Parse(ticker) is { } known ? await store.TranscriptAsync(known, quarter, cancellationToken) : null;

    private static async Task<Results<Ok<Consensus>, NotFound>> ConsensusOf(
        string ticker,
        string day,
        ConsensusStore store,
        CancellationToken cancellationToken
    ) => await ConsensusReadAsync(ticker, day, store, cancellationToken) is { } copy ? TypedResults.Ok(copy) : TypedResults.NotFound();

    private static async Task<Consensus?> ConsensusReadAsync(
        string ticker,
        string day,
        ConsensusStore store,
        CancellationToken cancellationToken
    ) =>
        Ticker.Parse(ticker) is { } known
        && DateOnly.TryParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var readOn)
            ? await store.ConsensusAsync(known, readOn, cancellationToken)
            : null;

    private static async Task<Results<Ok<IReadOnlyList<Relation>>, NotFound>> Relations(
        string ticker,
        KnowledgeSearch search,
        CancellationToken cancellationToken
    ) =>
        await RelationsReadAsync(ticker, search, cancellationToken) is { } relations ? TypedResults.Ok(relations) : TypedResults.NotFound();

    private static async Task<IReadOnlyList<Relation>?> RelationsReadAsync(
        string ticker,
        KnowledgeSearch search,
        CancellationToken cancellationToken
    ) => Ticker.Parse(ticker) is { } known ? await search.RelationsAsync(known, cancellationToken) : null;

    private static async Task<Ok<KnowledgeFound>> Search(string text, KnowledgeSearch search, CancellationToken cancellationToken) =>
        TypedResults.Ok(await search.FindAsync(text, cancellationToken));

    private static Task<KnowledgeFound> SearchReadAsync(string text, KnowledgeSearch search, CancellationToken cancellationToken) =>
        search.FindAsync(text, cancellationToken);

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
