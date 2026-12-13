using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Companies;

namespace Suwstocks.Ontology.Thesis;

public sealed class StartFollowingCompany : ActionDefinition<StartFollowingCompanyInput>
{
    public override ActionName Name => ActionName.StartFollowingCompany;

    public override string Description =>
        "Follows, by its ticker, a company in the ontology the owner does not follow: one he stopped following or one known only as another company's competitor. From then on it is in his followed companies and its basics are checked; the morning run researches it, with or without an accepted thesis, once it was researched before.";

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
        if (company is null)
        {
            return Refuse(ActionRefusal.CompanyUnknown);
        }
        if (company.Followed)
        {
            return Refuse(ActionRefusal.CompanyAlreadyFollowed);
        }
        await CompanyStore.SetFollowedAsync(scope, ticker, followed: true, cancellationToken);
        return Done(ticker.Value);
    }
}
