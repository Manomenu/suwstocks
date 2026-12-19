using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Companies;

namespace Suwstocks.Ontology.Knowledge;

public sealed class RecordPromise : ActionDefinition<RecordPromiseInput>
{
    private static readonly ValueKind[] Numbers = [ValueKind.Money, ValueKind.Percent, ValueKind.Count, ValueKind.Number];

    public override ActionName Name => ActionName.RecordPromise;

    public override string Description =>
        "Records what someone said will happen (the company, a regulator, a customer, a bank or another author, in their words), with its deadline or none, backed by a source document. It points at what will settle it: a fact of the company or of a factor it depends on that takes a number, with the promised value (low and high), or an initiative's stage. The same promise from another document adds its source. A promise is never a fact's value: it settles itself when the fact it points at is recorded.";

    public override IReadOnlySet<Actor> Actors => AllowedActors.OwnerAndAgents;

    internal override async Task<ActionOutcome<ActionEffect>> RunAsync(
        RecordPromiseInput input,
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
        if (
            input is not { Author: { Name: var authorName } author, Words: { } words }
            || string.IsNullOrWhiteSpace(authorName)
            || string.IsNullOrWhiteSpace(words)
        )
        {
            return Refuse(ActionRefusal.PromiseIncomplete);
        }
        if (Checked(input.Target, company) is not { } address)
        {
            return Refuse(ActionRefusal.PromiseTargetInvalid);
        }
        if (IndicatorRule.Of(address.Indicator).Part == FundamentalPart.Factor)
        {
            if (await KnowledgeStore.FactorAsync(scope, company.Value, address.Subject ?? "", cancellationToken) is not { } factor)
            {
                return Refuse(ActionRefusal.FactorUnknown);
            }
            address = address with { Owner = FactOwner.OfFactor(factor), Subject = null };
        }
        if (author.Kind == PromiseAuthorKind.Analysts && !await ConsensusHoldsAsync(scope, sourceInput, address, cancellationToken))
        {
            return Refuse(ActionRefusal.ConsensusNotInCopy);
        }
        if (
            (await KnowledgeStore.AddSourceAsync(scope, sourceInput, evidenceNeeded: true, cancellationToken)).IsRefused(
                out var source,
                out var refusal
            )
        )
        {
            return Refuse(refusal);
        }
        var promise = await PromiseStore.PromiseForChangeAsync(
            scope,
            address,
            author with
            {
                Name = authorName.Trim(),
            },
            words.Trim(),
            input.Deadline,
            cancellationToken
        );
        await PromiseStore.BackAsync(scope, promise, source, sourceInput.Evidence, cancellationToken);
        return Done(company.Value, new JournalSubject(JournalSubjectKind.Promise, promise));
    }

    private static async Task<bool> ConsensusHoldsAsync(
        ActionScope scope,
        SourceInput source,
        PromiseAddress address,
        CancellationToken cancellationToken
    ) =>
        source.Kind == SourceKind.Consensus
        && address is { Indicator: Indicator.Revenue, Subject: null, Low: { } low, High: { } high }
        && await ConsensusStore.CopyOfAsync(scope, source.Url, cancellationToken) is { } copy
        && copy.Copy.Company == address.Owner.Company
        && copy.Copy.ReadOn == source.PublishedOn
        && copy.Copy.Periods.Any(period => period.Period == address.Period && period.RevenueLow == low && period.RevenueHigh == high);

    private static PromiseAddress? Checked(PromiseTargetInput? target, Ticker company)
    {
        if (target is not { Indicator: { } indicator })
        {
            return null;
        }
        var rule = IndicatorRule.Of(indicator);
        if (!rule.SubjectFits(target.Subject, company) || rule.Part == FundamentalPart.Competitor)
        {
            return null;
        }
        var subject = target.Subject?.Name.Trim();
        if (indicator == Indicator.InitiativeStage)
        {
            return
                target is { Stage: { } stage and not InitiativeStage.Abandoned, Low: null, High: null }
                && string.IsNullOrWhiteSpace(target.Period)
                ? new PromiseAddress(FactOwner.OfCompany(company.Value), indicator, subject, null, stage, null, null)
                : null;
        }
        return
            Numbers.Contains(rule.Kind)
            && target is { Stage: null, Low: { } low, High: { } high }
            && low <= high
            && rule.Checked(new ObservationValueInput(Number: low)) is not null
            && rule.Checked(new ObservationValueInput(Number: high)) is not null
            && rule.TryPeriod(target.Period, out var period)
            ? new PromiseAddress(FactOwner.OfCompany(company.Value), indicator, subject, period, null, low, high)
            : null;
    }
}
