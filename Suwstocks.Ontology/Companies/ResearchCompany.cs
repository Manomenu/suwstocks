using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Companies;

public sealed class ResearchCompany : ActionDefinition<ResearchCompanyInput>
{
    public override ActionName Name => ActionName.ResearchCompany;

    public override string Description =>
        "Starts the product's researcher on a company already in the ontology, followed or not: an agent inside the app reads the company's SEC filings and records what they say as observations and events, each with its source, as the actor agent; list-research shows the run. The owner starts the first research of a company himself, with the button on its page or through Claude, once he has seen its red flags; adding a company starts none. On the button he picks the budget of that research as one of three profiles, light, recommended or extended, whose amounts research-budgets gives; the company keeps it. A run Claude or the app starts sends none and keeps the company's budget, recommended until the owner picked one. The app starts it by itself when he accepts its first thesis (that run looks back over the last days the settings name, 90 by default, instead of a month) and every morning for each followed company that was researched before; the button of the debug mode on his own machine starts it too (actor owner-in-debug). Refused while a run of the company is going.";

    public override IReadOnlySet<Actor> Actors => AllowedActors.ResearchStarters;

    internal override async Task<ActionOutcome<ActionEffect>> RunAsync(
        ResearchCompanyInput input,
        ActionScope scope,
        CancellationToken cancellationToken
    )
    {
        if (Ticker.Parse(input.Ticker) is not { } ticker)
        {
            return Refuse(ActionRefusal.TickerInvalid);
        }
        if (await CompanyStore.FindForChangeAsync(scope, ticker, cancellationToken) is null)
        {
            return Refuse(ActionRefusal.CompanyUnknown);
        }
        if (scope.Actor == Actor.Owner && input.Budget is { } budget)
        {
            await CompanyStore.SetResearchBudgetAsync(scope, ticker, budget, cancellationToken);
        }
        return await ResearchStore.StartAsync(scope, ticker, cancellationToken) is { } run
            ? Done(ticker.Value, new JournalSubject(JournalSubjectKind.ResearchRun, run))
            : Refuse(ActionRefusal.ResearchRunning);
    }
}
