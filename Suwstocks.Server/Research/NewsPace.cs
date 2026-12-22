namespace Suwstocks.Server.Research;

internal sealed class NewsPace(TimeProvider clock) : IDisposable
{
    public const int PerMinute = 50;

    public static readonly TimeSpan Window = TimeSpan.FromMinutes(1);

    private readonly SemaphoreSlim turn = new(1, 1);
    private readonly Queue<DateTimeOffset> sent = new();

    public async Task WaitAsync(CancellationToken cancellationToken)
    {
        await turn.WaitAsync(cancellationToken);
        try
        {
            if (sent.Count == PerMinute)
            {
                var wait = sent.Dequeue() + Window - clock.GetUtcNow();
                if (wait > TimeSpan.Zero)
                {
                    await Task.Delay(wait, clock, cancellationToken);
                }
            }
            sent.Enqueue(clock.GetUtcNow());
        }
        finally
        {
            turn.Release();
        }
    }

    public void Dispose() => turn.Dispose();
}
