using Microsoft.AspNetCore.Http.HttpResults;
using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Companies;
using Suwstocks.Server.Mcp;

namespace Suwstocks.Server.Api;

internal static class CompanyEndpoints
{
    public static readonly IReadOnlyList<ReadTool> Reads =
    [
        new(
            "list-companies",
            "/api/companies/",
            "Lists every company in the ontology with its ticker, its name and whether the owner follows it.",
            List
        ),
        new(
            "find-company",
            "/api/companies/{ticker}",
            "Reads one company by its ticker: its name and whether the owner follows it; null when no company has it.",
            FindAsync
        ),
        new(
            "company-history",
            "/api/companies/{ticker}/history",
            "Reads a company's history from the journal, newest first: who ran which action, when, what it changed and why.",
            History
        ),
        new(
            "company-budget",
            "/api/companies/{ticker}/budget",
            "Reads the budget profiles of a company's research: the one of its first research and the daily one of each research once its thesis is accepted; the owner sets them, Claude does not. research-budgets gives their amounts. null when no company has the ticker.",
            BudgetAsync
        ),
    ];

    public static void MapCompanies(this IEndpointRouteBuilder routes)
    {
        var companies = routes.MapGroup("/companies");
        companies.MapGet("/", List);
        companies.MapGet("/{ticker}", Find);
        companies.MapGet("/{ticker}/history", History);
        companies.MapGet("/{ticker}/budget", Budget);
    }

    private static Task<IReadOnlyList<Company>> List(CompanyStore store, CancellationToken cancellationToken) =>
        store.ListAsync(cancellationToken);

    private static async Task<Results<Ok<Company>, NotFound>> Find(
        string ticker,
        CompanyStore store,
        CancellationToken cancellationToken
    ) => await FindAsync(ticker, store, cancellationToken) is { } company ? TypedResults.Ok(company) : TypedResults.NotFound();

    private static async Task<Company?> FindAsync(string ticker, CompanyStore store, CancellationToken cancellationToken) =>
        Ticker.Parse(ticker) is { } known ? await store.FindAsync(known, cancellationToken) : null;

    private static async Task<Results<Ok<CompanyBudget>, NotFound>> Budget(
        string ticker,
        CompanyStore store,
        CancellationToken cancellationToken
    ) => await BudgetAsync(ticker, store, cancellationToken) is { } budget ? TypedResults.Ok(budget) : TypedResults.NotFound();

    private static async Task<CompanyBudget?> BudgetAsync(string ticker, CompanyStore store, CancellationToken cancellationToken) =>
        Ticker.Parse(ticker) is { } known ? await store.BudgetAsync(known, cancellationToken) : null;

    private static async Task<IReadOnlyList<JournalEntry>> History(string ticker, Journal journal, CancellationToken cancellationToken) =>
        Ticker.Parse(ticker) is { } known ? await journal.HistoryAsync(known.Value, cancellationToken) : [];
}
