using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Companies;

public sealed class StartFollowingCompany : ActionDefinition<StartFollowingCompanyInput>
{
    public override ActionName Name => ActionName.StartFollowingCompany;

    public override string Description =>
        "Starts following a US-listed company by its ticker, so it is monitored: a company new to the ontology also needs its name; one followed before needs only the ticker.";

    public override IReadOnlySet<Actor> Actors => AllowedActors.Owner;

    internal override async Task<ActionOutcome<ActionEffect>> RunAsync(
        StartFollowingCompanyInput input,
        ActionScope scope,
        CancellationToken cancellationToken
    )
    {
        if (Ticker.Parse(input.Ticker) is not { } ticker)
        {
            return Refuse(ActionRefusal.TickerInvalid);
        }
        var company = await CompanyStore.FindForChangeAsync(scope, ticker, cancellationToken);
        if (company is { Followed: true })
        {
            return Refuse(ActionRefusal.CompanyAlreadyFollowed);
        }
        if (company is not null)
        {
            await CompanyStore.SetFollowedAsync(scope, ticker, followed: true, cancellationToken);
            return Done(ticker.Value);
        }
        var name = input.Name?.Trim() ?? "";
        if (name.Length == 0)
        {
            return Refuse(ActionRefusal.CompanyNameMissing);
        }
        await CompanyStore.AddAsync(scope, new Company(ticker.Value, name, Followed: true), cancellationToken);
        return Done(ticker.Value);
    }
}
