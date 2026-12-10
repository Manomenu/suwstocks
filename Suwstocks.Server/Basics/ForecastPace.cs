namespace Suwstocks.Server.Basics;

internal sealed class ForecastPace(TimeProvider clock) : IDisposable
{
    public static readonly TimeSpan Gap = TimeSpan.FromSeconds(1.2);

    private readonly SemaphoreSlim turn = new(1, 1);
    private DateTimeOffset? last;

    public async Task WaitAsync(CancellationToken cancellationToken)
    {
        await turn.WaitAsync(cancellationToken);
        try
        {
            if (last is { } sent && sent + Gap - clock.GetUtcNow() is var wait && wait > TimeSpan.Zero)
            {
                await Task.Delay(wait, clock, cancellationToken);
            }
            last = clock.GetUtcNow();
        }
        finally
        {
            turn.Release();
        }
    }

    public void Dispose() => turn.Dispose();
}
