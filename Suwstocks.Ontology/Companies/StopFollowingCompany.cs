using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Companies;

public sealed class StopFollowingCompany : ActionDefinition<StopFollowingCompanyInput>
{
    public override ActionName Name => ActionName.StopFollowingCompany;

    public override string Description =>
        "Stops following a company by its ticker: it is no longer monitored, but it stays in the ontology with its history.";

    public override IReadOnlySet<Actor> Actors => AllowedActors.Owner;

    internal override async Task<ActionOutcome<ActionEffect>> RunAsync(
        StopFollowingCompanyInput input,
        ActionScope scope,
        CancellationToken cancellationToken
    )
    {
        if (Ticker.Parse(input.Ticker) is not { } ticker)
        {
            return Refuse(ActionRefusal.TickerInvalid);
        }
        var company = await CompanyStore.FindForChangeAsync(scope, ticker, cancellationToken);
        if (company is null)
        {
            return Refuse(ActionRefusal.CompanyUnknown);
        }
        if (!company.Followed)
        {
            return Refuse(ActionRefusal.CompanyNotFollowed);
        }
        await CompanyStore.SetFollowedAsync(scope, ticker, followed: false, cancellationToken);
        return Done(ticker.Value);
    }
}
