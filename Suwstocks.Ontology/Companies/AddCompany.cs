using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Companies;

public sealed class AddCompany : ActionDefinition<AddCompanyInput>
{
    public override ActionName Name => ActionName.AddCompany;

    public override string Description =>
        "Adds a US-listed company by its ticker and name so the owner gets to know it: its knowledge can be gathered and a thesis worked out. It is not followed yet: following starts when the owner accepts its first thesis.";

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
        var name = input.Name?.Trim() ?? "";
        if (name.Length == 0)
        {
            return Refuse(ActionRefusal.CompanyNameMissing);
        }
        await CompanyStore.AddAsync(scope, new Company(ticker.Value, name, Followed: false), cancellationToken);
        return Done(ticker.Value);
    }
}
