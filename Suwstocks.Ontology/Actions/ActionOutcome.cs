using System.Diagnostics.CodeAnalysis;

namespace Suwstocks.Ontology.Actions;

public abstract class ActionOutcome<T>
{
    private ActionOutcome() { }

    internal static ActionOutcome<T> Of(T value) => new Done(value);

    internal static ActionOutcome<T> Of(ActionRefusal reason) => new Refused(reason);

    public abstract TResult Match<TResult>(Func<T, TResult> done, Func<ActionRefusal, TResult> refused);

    internal abstract bool IsRefused([MaybeNullWhen(true)] out T value, out ActionRefusal reason);

    private sealed class Done(T value) : ActionOutcome<T>
    {
        public override TResult Match<TResult>(Func<T, TResult> done, Func<ActionRefusal, TResult> refused) => done(value);

        internal override bool IsRefused([MaybeNullWhen(true)] out T result, out ActionRefusal reason)
        {
            result = value;
            reason = default;
            return false;
        }
    }

    private sealed class Refused(ActionRefusal reason) : ActionOutcome<T>
    {
        public override TResult Match<TResult>(Func<T, TResult> done, Func<ActionRefusal, TResult> refused) => refused(reason);

        internal override bool IsRefused([MaybeNullWhen(true)] out T result, out ActionRefusal why)
        {
            result = default;
            why = reason;
            return true;
        }
    }
}
