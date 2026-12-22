namespace Suwstocks.Ontology.Actions;

public abstract class ActionDoor<TResult>
{
    public abstract TResult Open<TInput>(ActionDefinition<TInput> action)
        where TInput : IActionInput;
}
