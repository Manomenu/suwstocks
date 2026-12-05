using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Companies;

namespace Suwstocks.Ontology.Thesis;

public sealed class ReportNoThesis : ActionDefinition<ReportNoThesisInput>
{
    public override ActionName Name => ActionName.ReportNoThesis;

    public override string Description =>
        "Records that no thesis can be built for a company that has no accepted thesis yet, because not a single falsifiable assumption can be formed from its knowledge; "
        + "the reason says why, and the company page shows it until a thesis is accepted.";

    public override IReadOnlySet<Actor> Actors => AllowedActors.Agents;

    internal override async Task<ActionOutcome<ActionEffect>> RunAsync(
        ReportNoThesisInput input,
        ActionScope scope,
        CancellationToken cancellationToken
    )
    {
        if (Ticker.Parse(input.Company) is not { } company)
        {
            return Refuse(ActionRefusal.TickerInvalid);
        }
        if (await CompanyStore.FindForChangeAsync(scope, company, cancellationToken) is null)
        {
            return Refuse(ActionRefusal.CompanyUnknown);
        }
        if (AssumptionRules.Trimmed(input.Reason) is not { } reason)
        {
            return Refuse(ActionRefusal.ReasonMissing);
        }
        if (await ThesisStore.ThesisForChangeAsync(scope, company.Value, cancellationToken) is { Sentence: not null })
        {
            return Refuse(ActionRefusal.ThesisAccepted);
        }
        await ThesisStore.SaveThesisAsync(
            scope,
            company.Value,
            new ThesisRow(Sentence: null, MarketBlind: null, reason),
            cancellationToken
        );
        return Done(company.Value);
    }
}
