using Microsoft.AspNetCore.Http.HttpResults;
using Suwstocks.Ontology.Companies;
using Suwstocks.Ontology.Threads;
using Suwstocks.Server.Mcp;

namespace Suwstocks.Server.Api;

internal static class ThreadEndpoints
{
    public static readonly IReadOnlyList<ReadTool> Reads =
    [
        new(
            "reading-list",
            "/api/reading-list/",
            "Reads the owner's reading list, the app's opening screen, in its order: the unread entries only, each a thread with new events (its title, the summaries of what changed since the owner last read it, oldest first and at most the three newest, how many earlier ones are left out, whether the owner read it before, the verdict of its newest event, the assumption with its state, the number of sources of what changed, and a thesis proposal it led to), a waiting thesis proposal, or a finished or failed research run; first what changed an assumption's state or proposes a change of the thesis, then the rest, newest first. Each entry has its kind and id for mark-as-read.",
            ReadingList
        ),
        new(
            "company-threads",
            "/api/companies/{ticker}/threads",
            "Reads a company's threads, newest first: each with its assumption (none: outside the thesis), title, whether it is closed (resolved or noise) or its assumption was removed, whether the owner has unread events in it, and its timeline of events (newest first) with their sources, the current verdict toward the thread's assumption, the summary written when the event was added and who wrote it. Also every verdict of the company's events (noise included) with its reason and author: the current ones, and the replaced ones with when they were replaced. Null for a ticker that is not a US ticker.",
            ThreadsAsync
        ),
    ];

    public static void MapThreads(this IEndpointRouteBuilder routes)
    {
        routes.MapGroup("/reading-list").MapGet("/", ReadingList);
        routes.MapGroup("/companies/{ticker}").MapGet("/threads", Threads);
    }

    private static Task<IReadOnlyList<ReadingEntry>> ReadingList(ThreadStore store, CancellationToken cancellationToken) =>
        store.ReadingListAsync(cancellationToken);

    private static async Task<Results<Ok<CompanyThreads>, NotFound>> Threads(
        string ticker,
        ThreadStore store,
        CancellationToken cancellationToken
    ) => await ThreadsAsync(ticker, store, cancellationToken) is { } threads ? TypedResults.Ok(threads) : TypedResults.NotFound();

    private static async Task<CompanyThreads?> ThreadsAsync(string ticker, ThreadStore store, CancellationToken cancellationToken) =>
        Ticker.Parse(ticker) is { } known ? await store.ThreadsAsync(known, cancellationToken) : null;
}
