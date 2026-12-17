using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Knowledge;

namespace Suwstocks.Ontology.Thesis;

public sealed class ChangeAssumptionState : ActionDefinition<ChangeAssumptionStateInput>
{
    public override ActionName Name => ActionName.ChangeAssumptionState;

    public override string Description =>
        "Changes the state of one assumption of a company's thesis (holds, strengthened, under pressure, broken) on the owner's word, with the id of "
        + "the event that caused it when one did; a broken assumption marks the company's thesis for rethinking. The state is the owner's view of the "
        + "thesis: an agent never changes it, it proposes a new state in the assumption's thread (open-thread, extend-thread), and accepting that "
        + "proposal (accept-proposal) runs this action.";

    public override IReadOnlySet<Actor> Actors => AllowedActors.Owner;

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
