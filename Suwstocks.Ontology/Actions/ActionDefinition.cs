namespace Suwstocks.Ontology.Actions;

public abstract class ActionDefinition<TInput> : RegisteredAction
    where TInput : IActionInput
{
    internal abstract Task<ActionOutcome<ActionEffect>> RunAsync(TInput input, ActionScope scope, CancellationToken cancellationToken);

    public sealed override TResult OpenAt<TResult>(ActionDoor<TResult> door)
    {
        ArgumentNullException.ThrowIfNull(door);
        return door.Open(this);
    }

    private protected static ActionOutcome<ActionEffect> Done(string company) =>
        ActionOutcome<ActionEffect>.Of(new ActionEffect(company, Change: null));

    private protected static ActionOutcome<ActionEffect> Refuse(ActionRefusal reason) => ActionOutcome<ActionEffect>.Of(reason);
}
