using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Companies;

namespace Suwstocks.Ontology.Thesis;

public sealed class StartFollowingCompany : ActionDefinition<StartFollowingCompanyInput>
{
    public override ActionName Name => ActionName.StartFollowingCompany;

    public override string Description =>
        "Follows again, by its ticker, a company the owner stopped following, so its thesis is monitored again. A company is followed by itself when the owner accepts its first thesis; one without an accepted thesis cannot be followed.";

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
        if (await ThesisStore.ThesisForChangeAsync(scope, ticker.Value, cancellationToken) is not { Sentence: not null })
        {
            return Refuse(ActionRefusal.ThesisMissing);
        }
        await CompanyStore.SetFollowedAsync(scope, ticker, followed: true, cancellationToken);
        return Done(ticker.Value);
    }
}
