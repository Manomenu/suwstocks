namespace Suwstocks.Ontology.Actions;

public abstract class ActionFollower
{
    private protected ActionFollower() { }

    internal abstract Task FollowAsync(ActionName action, ActionEffect effect, ActionScope scope, CancellationToken cancellationToken);
}
