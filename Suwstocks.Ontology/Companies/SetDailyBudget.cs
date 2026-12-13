using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Companies;

public sealed class SetDailyBudget : ActionDefinition<SetDailyBudgetInput>
{
    public override ActionName Name => ActionName.SetDailyBudget;

    public override string Description =>
        "Sets, by its ticker, the daily budget of a company's research once its thesis is accepted, the morning one included, as one of three profiles: light, recommended (every company starts with it) or extended, whose amounts research-budgets gives. Only the owner sets it, on the company's page; Claude does not.";

    public override IReadOnlySet<Actor> Actors => AllowedActors.OwnerOnScreen;

    internal override async Task<ActionOutcome<ActionEffect>> RunAsync(
        SetDailyBudgetInput input,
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
        await CompanyStore.SetDailyBudgetAsync(scope, ticker, input.Budget, cancellationToken);
        return Done(ticker.Value);
    }
}
