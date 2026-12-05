namespace Suwstocks.Twins.Sec;

internal sealed class SecState
{
    private int requestCount;
    private int throttled;

    public int RequestCount => Volatile.Read(ref requestCount);

    public bool Throttled => Volatile.Read(ref throttled) == 1;

    public SecState Throttle()
    {
        Volatile.Write(ref throttled, 1);
        return this;
    }

    internal void CountRequest() => Interlocked.Increment(ref requestCount);
}
