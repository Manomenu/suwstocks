using Microsoft.Extensions.Options;

namespace Suwstocks.Server.Research;

internal sealed class MorningRun(MorningClock mornings, IOptions<MorningRunOptions> options, TimeProvider clock, MorningStart start)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (options.Value.Enabled && !stoppingToken.IsCancellationRequested)
        {
            var morning = mornings.Last(mornings.Now);
            await start.StartDueAsync(morning, stoppingToken);
            var wait = mornings.Next(morning) - mornings.Now;
            await Task.Delay(wait > TimeSpan.Zero ? wait : TimeSpan.Zero, clock, stoppingToken);
        }
    }
}
