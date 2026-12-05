namespace Suwstocks.Ontology.Actions;

public abstract class ActionOutcome<T>
{
    private ActionOutcome() { }

    internal static ActionOutcome<T> Of(T value) => new Done(value);

    internal static ActionOutcome<T> Of(ActionRefusal reason) => new Refused(reason);

    public abstract TResult Match<TResult>(Func<T, TResult> done, Func<ActionRefusal, TResult> refused);

    private sealed class Done(T value) : ActionOutcome<T>
    {
        public override TResult Match<TResult>(Func<T, TResult> done, Func<ActionRefusal, TResult> refused) => done(value);
    }

    private sealed class Refused(ActionRefusal reason) : ActionOutcome<T>
    {
        public override TResult Match<TResult>(Func<T, TResult> done, Func<ActionRefusal, TResult> refused) => refused(reason);
    }
}
