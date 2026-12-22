using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Companies;

namespace Suwstocks.Ontology.Knowledge;

public sealed class RecordInsiderTrade : ActionDefinition<RecordInsiderTradeInput>
{
    public override ActionName Name => ActionName.RecordInsiderTrade;

    public override string Description =>
        "Records an opportunistic insider trade read by code from the insider's own filing: who, in what role, bought or sold, how many shares, at what average price and on what day. One filing records each direction once; recording it again changes nothing.";

    public override IReadOnlySet<Actor> Actors => AllowedActors.Researcher;

    internal override async Task<ActionOutcome<ActionEffect>> RunAsync(
        RecordInsiderTradeInput input,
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
            string.IsNullOrWhiteSpace(input.Accession)
            || string.IsNullOrWhiteSpace(input.Insider)
            || input.Shares <= 0
            || input.Price <= 0
            || input.TradedOn == default
        )
        {
            return Refuse(ActionRefusal.TradeInvalid);
        }
        if (await EventStore.TradeRecordedAsync(scope, input.Accession.Trim(), input.Direction, cancellationToken) is { } same)
        {
            return Done(company.Value, new JournalSubject(JournalSubjectKind.Event, same));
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
        var added = await EventStore.AddAsync(
            scope,
            company.Value,
            EventKind.InsiderTrade,
            input.Insider.Trim(),
            input.TradedOn,
            null,
            cancellationToken
        );
        await EventStore.BackAsync(scope, added, source, sourceInput.Evidence, cancellationToken);
        await EventStore.AddTradeAsync(scope, added, input, cancellationToken);
        return Done(company.Value, new JournalSubject(JournalSubjectKind.Event, added));
    }
}
