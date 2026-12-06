using Microsoft.AspNetCore.Http.HttpResults;
using Suwstocks.Ontology.Companies;
using Suwstocks.Ontology.Thesis;
using Suwstocks.Server.Mcp;

namespace Suwstocks.Server.Api;

internal static class ThesisEndpoints
{
    public static readonly IReadOnlyList<ReadTool> Reads =
    [
        new(
            "company-thesis",
            "/api/companies/{ticker}/thesis",
            "Reads a company's thesis: its sentence, the optional line on what the market does not see, its current assumptions (id, kind, claim, what each looks at in the knowledge, breaking threshold, time horizon, state), whether it is marked for rethinking because an assumption broke, the reason when no thesis could be built, and the proposals waiting for the owner. Null for a ticker that is not a US ticker.",
            ThesisAsync
        ),
        new(
            "thesis-history",
            "/api/companies/{ticker}/thesis/history",
            "Reads the history of a company's thesis, newest first: every proposal, decision, change and state change with who, when, why, what changed, the event that caused a state change, and the ids of the assumptions each entry concerns (filter on them for the history of one assumption). Null for a ticker that is not a US ticker.",
            HistoryAsync
        ),
    ];

    public static void MapThesis(this IEndpointRouteBuilder routes)
    {
        var company = routes.MapGroup("/companies/{ticker}");
        company.MapGet("/thesis", Thesis);
        company.MapGet("/thesis/history", History);
    }

    private static async Task<Results<Ok<CompanyThesis>, NotFound>> Thesis(
        string ticker,
        ThesisStore store,
        CancellationToken cancellationToken
    ) => await ThesisAsync(ticker, store, cancellationToken) is { } thesis ? TypedResults.Ok(thesis) : TypedResults.NotFound();

    private static async Task<CompanyThesis?> ThesisAsync(string ticker, ThesisStore store, CancellationToken cancellationToken) =>
        Ticker.Parse(ticker) is { } known ? await store.ThesisAsync(known, cancellationToken) : null;

    private static async Task<Results<Ok<IReadOnlyList<ThesisHistoryEntry>>, NotFound>> History(
        string ticker,
        ThesisStore store,
        CancellationToken cancellationToken
    ) => await HistoryAsync(ticker, store, cancellationToken) is { } history ? TypedResults.Ok(history) : TypedResults.NotFound();

    private static async Task<IReadOnlyList<ThesisHistoryEntry>?> HistoryAsync(
        string ticker,
        ThesisStore store,
        CancellationToken cancellationToken
    ) => Ticker.Parse(ticker) is { } known ? await store.HistoryAsync(known, cancellationToken) : null;
}
