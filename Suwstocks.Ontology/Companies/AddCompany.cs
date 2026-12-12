using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Companies;

public sealed class AddCompany(NameOfListed nameOf) : ActionDefinition<AddCompanyInput>
{
    public override ActionName Name => ActionName.AddCompany;

    public override string Description =>
        "Adds a US-listed company by its ticker and follows it from that moment: it is in the owner's followed companies. Its name is always the official one from the list of companies listed in the USA (the ticker when the list has no such company), never one sent with it. Adding it starts no research: the app checks its basics at once, for free, and the owner starts its first research when he wants it, within the budget of the profile he picked here (recommended when he picks none, and always when Claude adds it): light $0.02, recommended $0.05, extended $0.15. After the first research, the morning run researches it every day.";

    public override IReadOnlySet<Actor> Actors => AllowedActors.Owner;

    internal override async Task<ActionOutcome<ActionEffect>> RunAsync(
        AddCompanyInput input,
        ActionScope scope,
        CancellationToken cancellationToken
    )
    {
        if (Ticker.Parse(input.Ticker) is not { } ticker)
        {
            return Refuse(ActionRefusal.TickerInvalid);
        }
        if (await CompanyStore.FindForChangeAsync(scope, ticker, cancellationToken) is not null)
        {
            return Refuse(ActionRefusal.CompanyAlreadyKnown);
        }
        if (await nameOf(ticker, cancellationToken) is not { } name)
        {
            return Refuse(ActionRefusal.CompanyNameUnavailable);
        }
        var budget = scope.Actor == Actor.Owner ? input.Budget ?? BudgetProfile.Recommended : BudgetProfile.Recommended;
        await CompanyStore.AddAsync(scope, new Company(ticker.Value, name, Followed: true), budget, cancellationToken);
        return Done(ticker.Value);
    }
}
