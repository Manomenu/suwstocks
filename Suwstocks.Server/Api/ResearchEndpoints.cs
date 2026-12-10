using Microsoft.Extensions.Options;
using Suwstocks.Ontology.Companies;
using Suwstocks.Server.Mcp;
using Suwstocks.Server.Research;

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
        new(
            "research-checks",
            "/api/research/checks",
            "Lists every followed company with when it was last checked, that is when its latest research finished without failure, whether that is more than 24 hours ago or never (overdue), whether that was at or after this morning's run time (checked this morning), and when the app checks it next: the next morning run, in which it researches every followed company by itself.",
            Checks
        ),
        new(
            "research-budgets",
            "/api/research/budgets",
            "Lists the three budget profiles of a research (light, recommended, extended) with the most in dollars a first research and a daily research of a company with an accepted thesis spends in each. A research never starts a reply its budget cannot pay for.",
            Budgets
        ),
    ];

    public static void MapResearch(this IEndpointRouteBuilder routes)
    {
        var research = routes.MapGroup("/research");
        research.MapGet("/", List);
        research.MapGet("/checks", Checks);
        research.MapGet("/budgets", Budgets);
    }

    private static Task<IReadOnlyList<ResearchRun>> List(ResearchStore store, CancellationToken cancellationToken) =>
        store.LatestAsync(cancellationToken);

    private static IReadOnlyList<BudgetOption> Budgets(IOptions<ResearchOptions> options, IResearchModel model) =>
        options.Value.BudgetOptions(model.Name);

    private static async Task<IReadOnlyList<CompanyCheck>> Checks(
        ResearchStore store,
        MorningClock mornings,
        CancellationToken cancellationToken
    )
    {
        var now = mornings.Now;
        var last = mornings.Last(now);
        var next = mornings.Next(now);
        return [.. (await store.FollowedAsync(cancellationToken)).Select(company => CompanyCheck.Of(company, now, last, next))];
    }
}
