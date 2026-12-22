namespace Suwstocks.Server.Research;

internal sealed class SecPace(TimeProvider clock) : IDisposable
{
    public static readonly TimeSpan Gap = TimeSpan.FromMilliseconds(125);

    private readonly SemaphoreSlim turn = new(1, 1);
    private DateTimeOffset next = DateTimeOffset.MinValue;

    public async Task WaitAsync(CancellationToken cancellationToken)
    {
        await turn.WaitAsync(cancellationToken);
        try
        {
            var wait = next - clock.GetUtcNow();
            if (wait > TimeSpan.Zero)
            {
                await Task.Delay(wait, clock, cancellationToken);
            }
            next = clock.GetUtcNow() + Gap;
        }
        finally
        {
            turn.Release();
        }
    }

    public void Dispose() => turn.Dispose();
}
