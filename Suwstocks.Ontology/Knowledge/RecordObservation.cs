using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Companies;

namespace Suwstocks.Ontology.Knowledge;

public sealed class RecordObservation(NameOfListed nameOf) : ActionDefinition<RecordObservationInput>
{
    public override ActionName Name => ActionName.RecordObservation;

    public override string Description =>
        "Records a value of one fact about a followed company (an indicator, with its subject and period where the indicator has them), backed by a source document; a value equal to the one that holds adds its source to it instead. What a revenue engine or a cost line depends on names an outside factor, which exists once for every company; factor-level records that factor's value for a period (the subject is the factor's name), shared by every company that depends on it. Refused without a source.";

    public override IReadOnlySet<Actor> Actors => AllowedActors.OwnerAndAgents;

    internal override async Task<ActionOutcome<ActionEffect>> RunAsync(
        RecordObservationInput input,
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
        if (input.Source is not { } sourceInput)
        {
            return Refuse(ActionRefusal.SourceMissing);
        }
        if (!SourceCheck.IsValid(sourceInput))
        {
            return Refuse(ActionRefusal.SourceInvalid);
        }
        if (input.Indicator is not { } indicator)
        {
            return Refuse(ActionRefusal.IndicatorMissing);
        }
        var rule = IndicatorRule.Of(indicator);
        if (!rule.TryPeriod(input.Period, out var period))
        {
            return Refuse(ActionRefusal.PeriodInvalid);
        }
        if (rule.Checked(input.Value) is not { } value)
        {
            return Refuse(ActionRefusal.ValueInvalid);
        }
        if (!rule.SubjectFits(input.Subject, company))
        {
            return Refuse(ActionRefusal.SubjectInvalid);
        }
        var rival = rule.Part == FundamentalPart.Competitor ? Ticker.Parse(input.Subject?.Ticker) : null;
        if (rival is { } competitor && await CompanyStore.FindForChangeAsync(scope, competitor, cancellationToken) is null)
        {
            if (await nameOf(competitor, cancellationToken) is not { } competitorName)
            {
                return Refuse(ActionRefusal.CompanyNameUnavailable);
            }
            await CompanyStore.AddAsync(scope, new Company(competitor.Value, competitorName, Followed: false), cancellationToken);
        }
        long? factor = null;
        if (rule.Part == FundamentalPart.Factor)
        {
            factor = await KnowledgeStore.FactorAsync(scope, company.Value, input.Subject?.Name.Trim() ?? "", cancellationToken);
            if (factor is null)
            {
                return Refuse(ActionRefusal.FactorUnknown);
            }
        }
        var named = rule.Part is FundamentalPart.RevenueEngine or FundamentalPart.CostLine or FundamentalPart.Initiative
            ? input.Subject?.Name.Trim()
            : null;
        var address = new SlotAddress(
            factor is { } owned ? FactOwner.OfFactor(owned) : FactOwner.OfCompany(company.Value),
            indicator,
            named,
            rival?.Value,
            period
        );

        if (
            (await KnowledgeStore.AddSourceAsync(scope, sourceInput, evidenceNeeded: true, cancellationToken)).IsRefused(
                out var source,
                out var refusal
            )
        )
        {
            return Refuse(refusal);
        }
        var slot = await KnowledgeStore.SlotForChangeAsync(scope, address, cancellationToken);
        var claims = await KnowledgeStore.ClaimsAsync(scope, slot, cancellationToken);
        var backing = claims.Select(claim => (claim.Row.Id, claim.Primary)).ToList();
        var current = CurrentObservation.Of(backing);
        var same = claims
            .Where(claim =>
                claim.Row.Value == value
                && (rule.Accumulates || CurrentObservation.StatusOf((claim.Row.Id, claim.Primary), backing) != ObservationStatus.Superseded)
            )
            .Select(claim => (long?)claim.Row.Id)
            .FirstOrDefault();
        var observation = same ?? await KnowledgeStore.AddObservationAsync(scope, slot, value, cancellationToken);
        await KnowledgeStore.BackObservationAsync(scope, observation, source, sourceInput.Evidence, cancellationToken);
        if (KnowledgeStore.DependsOn.Contains(KebabCase.Of(indicator)) && value is TextValue { Text: var depended })
        {
            await KnowledgeStore.FactorForChangeAsync(scope, depended, cancellationToken);
        }
        if (indicator == Indicator.Leader && current is not null && value is TextValue { Text: var leader })
        {
            var change = same is null
                ? await EventStore.AddAsync(
                    scope,
                    company.Value,
                    EventKind.ManagementChange,
                    leader,
                    sourceInput.PublishedOn,
                    null,
                    cancellationToken
                )
                : await EventStore.LeaderChangeAsync(scope, company.Value, leader, cancellationToken);
            if (change is { } changeEvent)
            {
                await EventStore.BackAsync(scope, changeEvent, source, sourceInput.Evidence, cancellationToken);
            }
        }
        return Done(company.Value, new JournalSubject(JournalSubjectKind.Observation, observation));
    }
}
