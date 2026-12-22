namespace Suwstocks.Ontology.Actions;

public sealed class ActionRegistry
{
    public ActionRegistry(IEnumerable<RegisteredAction> actions)
    {
        Actions = [.. actions.OrderBy(action => action.Name)];
        var wrong = Enum.GetValues<ActionName>().Where(name => Actions.Count(action => action.Name == name) != 1).ToList();
        if (wrong.Count > 0)
        {
            throw new InvalidOperationException(
                $"Every action name needs exactly one registered action, and these have none or several: {string.Join(", ", wrong.Select(KebabCase.Of))}. "
                    + "Fix: register the action's class once in OntologyServices with AddSingleton<RegisteredAction, TheAction>()."
            );
        }
    }

    public IReadOnlyList<RegisteredAction> Actions { get; }
}
