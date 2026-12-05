using Microsoft.AspNetCore.Http.HttpResults;
using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Companies;

namespace Suwstocks.Server.Api;

internal static class CompanyEndpoints
{
    public static void MapCompanies(this IEndpointRouteBuilder routes)
    {
        var companies = routes.MapGroup("/companies");
        companies.MapGet("/", List);
        companies.MapGet("/{ticker}", Find);
        companies.MapGet("/{ticker}/history", History);
    }

    private static Task<IReadOnlyList<Company>> List(CompanyStore store, CancellationToken cancellationToken) =>
        store.ListAsync(cancellationToken);

    private static async Task<Results<Ok<Company>, NotFound>> Find(string ticker, CompanyStore store, CancellationToken cancellationToken)
    {
        var company = Ticker.Parse(ticker) is { } known ? await store.FindAsync(known, cancellationToken) : null;
        return company is null ? TypedResults.NotFound() : TypedResults.Ok(company);
    }

    private static async Task<IReadOnlyList<JournalEntry>> History(string ticker, Journal journal, CancellationToken cancellationToken) =>
        Ticker.Parse(ticker) is { } known ? await journal.HistoryAsync(known.Value, cancellationToken) : [];
}
