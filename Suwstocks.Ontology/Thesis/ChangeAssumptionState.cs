using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Knowledge;

namespace Suwstocks.Ontology.Thesis;

public sealed class ChangeAssumptionState : ActionDefinition<ChangeAssumptionStateInput>
{
    public override ActionName Name => ActionName.ChangeAssumptionState;

    public override string Description =>
        "Changes the state of one assumption of a company's thesis (holds, strengthened, under pressure, broken), with the reason and, when an event caused it, "
        + "the event's id. The only change to a thesis an agent or Claude makes without the owner; a broken assumption marks the company's thesis for rethinking.";

    public override IReadOnlySet<Actor> Actors => AllowedActors.AgentsOrOnOwnersBehalf;

    internal override async Task<ActionOutcome<ActionEffect>> RunAsync(
        ChangeAssumptionStateInput input,
        ActionScope scope,
        CancellationToken cancellationToken
    )
    {
        if (await ThesisStore.AssumptionForChangeAsync(scope, input.Assumption, cancellationToken) is not { } assumption)
        {
            return Refuse(ActionRefusal.AssumptionUnknown);
        }
        if (input.State is not { } state)
        {
            return Refuse(ActionRefusal.StateMissing);
        }
        if (AssumptionRules.Trimmed(input.Reason) is null)
        {
            return Refuse(ActionRefusal.ReasonMissing);
        }
        if (
            input.Event is { } id
            && (await EventStore.FindForChangeAsync(scope, id, cancellationToken) is not { } cause || cause.Company != assumption.Company)
        )
        {
            return Refuse(ActionRefusal.EventUnknown);
        }
        if (assumption.CurrentState == state)
        {
            return Refuse(ActionRefusal.StateUnchanged);
        }
        var change = await ThesisStore.AddStateAsync(scope, assumption.Id, state, input.Event, cancellationToken);
        return Done(assumption.Company, new JournalSubject(JournalSubjectKind.AssumptionState, change));
    }
}
