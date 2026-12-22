namespace Suwstocks.Ontology.Actions;

public abstract class RegisteredAction
{
    private protected RegisteredAction() { }

    public abstract ActionName Name { get; }

    public abstract string Description { get; }

    public abstract IReadOnlySet<Actor> Actors { get; }

    public abstract TResult OpenAt<TResult>(ActionDoor<TResult> door);
}
