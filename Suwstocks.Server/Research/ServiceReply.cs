namespace Suwstocks.Server.Research;

internal abstract class ServiceReply<T, TFailure>
    where TFailure : struct, Enum
{
    private ServiceReply() { }

    public static ServiceReply<T, TFailure> Of(T value) => new Answered(value);

    public static ServiceReply<T, TFailure> Of(TFailure failure) => new Failed(failure);

    public abstract TResult Match<TResult>(Func<T, TResult> answered, Func<TFailure, TResult> failed);

    private sealed class Answered(T value) : ServiceReply<T, TFailure>
    {
        public override TResult Match<TResult>(Func<T, TResult> answered, Func<TFailure, TResult> failed) => answered(value);
    }

    private sealed class Failed(TFailure failure) : ServiceReply<T, TFailure>
    {
        public override TResult Match<TResult>(Func<T, TResult> answered, Func<TFailure, TResult> failed) => failed(failure);
    }
}
