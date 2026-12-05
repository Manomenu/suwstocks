using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Companies;

namespace Suwstocks.Ontology.Knowledge;

public sealed class RecordEvent : ActionDefinition<RecordEventInput>
{
    public override ActionName Name => ActionName.RecordEvent;

    public override string Description =>
        "Records something that happened to a followed company, backed by a source document: a new event needs its kind, title and day; a source of an event already known (or of the event named by its id) is added to that event. Refused without a source.";

    public override IReadOnlySet<Actor> Actors => AllowedActors.Agents;

    internal override async Task<ActionOutcome<ActionEffect>> RunAsync(
        RecordEventInput input,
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
        var source = await KnowledgeStore.AddSourceAsync(scope, sourceInput, cancellationToken);
        var known = await EventStore.BackedByAsync(scope, company.Value, source, input.Kind, input.OccurredOn, cancellationToken);
        if (input.Event is { } id)
        {
            if (await EventStore.FindForChangeAsync(scope, id, cancellationToken) is not { } named || named.Company != company.Value)
            {
                return Refuse(ActionRefusal.EventUnknown);
            }
            known = named.Id;
        }
        if (known is { } same)
        {
            await EventStore.BackAsync(scope, same, source, cancellationToken);
            return Done(company.Value, new JournalSubject(JournalSubjectKind.Event, same));
        }
        if (input is not { Kind: { } kind, OccurredOn: { } occurredOn, Title: { } title } || string.IsNullOrWhiteSpace(title))
        {
            return Refuse(ActionRefusal.EventIncomplete);
        }
        var added = await EventStore.AddAsync(scope, company.Value, kind, title.Trim(), occurredOn, cancellationToken);
        await EventStore.BackAsync(scope, added, source, cancellationToken);
        return Done(company.Value, new JournalSubject(JournalSubjectKind.Event, added));
    }
}
