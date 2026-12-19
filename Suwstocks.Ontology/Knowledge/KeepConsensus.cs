using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Companies;

namespace Suwstocks.Ontology.Knowledge;

public sealed class KeepConsensus : ActionDefinition<KeepConsensusInput>
{
    public override ActionName Name => ActionName.KeepConsensus;

    public override string Description =>
        "Keeps the app's copy of the analysts' consensus of a company as read on one day, period by period (revenue and earnings per share: average, lowest, highest, how many analysts, the average days ago and the revisions), so an analysts' promise cites it and anyone checks it later; the researcher keeps it when it first reads the consensus that day, and a day already kept stays as it was.";

    public override IReadOnlySet<Actor> Actors => AllowedActors.Researcher;

    internal override async Task<ActionOutcome<ActionEffect>> RunAsync(
        KeepConsensusInput input,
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
        var revenue = IndicatorRule.Of(Indicator.Revenue);
        if (
            input.ReadOn == default
            || input.Url is not { IsAbsoluteUri: true, Scheme: "https" or "http" }
            || input.Periods is not [_, ..]
            || input.Periods.Any(period =>
                period.Ends == default || !revenue.TryPeriod(period.Period, out var label) || label != period.Period
            )
        )
        {
            return Refuse(ActionRefusal.ConsensusInvalid);
        }
        await ConsensusStore.KeepAsync(scope, company.Value, input, cancellationToken);
        return Done(company.Value);
    }
}
