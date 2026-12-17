namespace Suwstocks.Ontology.Actions;

public abstract class ActionDefinition<TInput> : RegisteredAction
    where TInput : IActionInput
{
    internal abstract Task<ActionOutcome<ActionEffect>> RunAsync(TInput input, ActionScope scope, CancellationToken cancellationToken);

    internal Task<ActionOutcome<ActionEffect>> RunAlongAsync(TInput input, ActionScope scope, CancellationToken cancellationToken) =>
        RunAlongAsync(input, scope, AlongActor(scope.Actor), cancellationToken);

    internal async Task<ActionOutcome<ActionEffect>> RunAlongAsync(
        TInput input,
        ActionScope scope,
        Actor by,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(scope);
        if (!Actors.Contains(by))
        {
            return Refuse(ActionRefusal.ActorNotAllowed);
        }
        var outcome = await RunAsync(input, scope.By(by), cancellationToken);
        if (!outcome.IsRefused(out var effect, out _))
        {
            scope.Ran(new RanAlong(by, Name, effect, input.Reason));
        }
        return outcome;
    }

    public sealed override TResult OpenAt<TResult>(ActionDoor<TResult> door)
    {
        ArgumentNullException.ThrowIfNull(door);
        return door.Open(this);
    }

    private protected static ActionOutcome<ActionEffect> Done(string company, JournalSubject? subject = null) =>
        ActionOutcome<ActionEffect>.Of(new ActionEffect(company, subject));

    private protected static ActionOutcome<ActionEffect> Refuse(ActionRefusal reason) => ActionOutcome<ActionEffect>.Of(reason);

    private Actor AlongActor(Actor actor) => !Actors.Contains(actor) && AllowedActors.Owner.Contains(actor) ? Actor.OwnerViaAgent : actor;
}
