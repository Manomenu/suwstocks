namespace Suwstocks.Server.Replay;

internal sealed class ReplayLoad(ReplayDays days) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken) => days.LoadAsync(cancellationToken);

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
