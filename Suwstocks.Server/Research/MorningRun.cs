using Microsoft.Extensions.Options;

namespace Suwstocks.Server.Research;

internal sealed class MorningRun(MorningClock mornings, IOptions<MorningRunOptions> options, TimeProvider clock, MorningStart start)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (options.Value.Enabled && !stoppingToken.IsCancellationRequested)
        {
            var now = mornings.Now;
            await start.StartDueAsync(mornings.Last(now), stoppingToken);
            await Task.Delay(mornings.Next(now) - now, clock, stoppingToken);
        }
    }
}
