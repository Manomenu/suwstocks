using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Companies;

public sealed class AddCompany(NameOfListed nameOf) : ActionDefinition<AddCompanyInput>
{
    public override ActionName Name => ActionName.AddCompany;

    public override string Description =>
        "Adds a US-listed company by its ticker so the owner gets to know it: its knowledge can be gathered and a thesis worked out. It is not followed yet: following starts when the owner accepts its first thesis. Its name is always the official one from the list of companies listed in the USA (the ticker when the list has no such company), never one sent with it. Adding it starts its research at once.";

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
        if ((await nameOf(ticker, cancellationToken)).ShownFor(ticker) is not { } name)
        {
            return Refuse(ActionRefusal.CompanyNameUnavailable);
        }
        await CompanyStore.AddAsync(scope, new Company(ticker.Value, name, Followed: false), cancellationToken);
        var research = await scope.RunAlongAsync(new ResearchCompany(), new ResearchCompanyInput(ticker.Value), cancellationToken);
        return research.IsRefused(out _, out var refused) ? Refuse(refused) : Done(ticker.Value);
    }
}
