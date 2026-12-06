using Microsoft.Extensions.Options;
using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Companies;

namespace Suwstocks.Server.Research;

internal sealed partial class MorningRun(
    MorningClock mornings,
    IOptions<MorningRunOptions> options,
    TimeProvider clock,
    ActionPipeline pipeline,
    ActionRegistry registry,
    ResearchStore runs,
    ILogger<MorningRun> logger
) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (options.Value.Enabled && !stoppingToken.IsCancellationRequested)
        {
            var now = mornings.Now;
            await StartDueAsync(mornings.Last(now), stoppingToken);
            await Task.Delay(mornings.Next(now) - now, clock, stoppingToken);
        }
    }

    private async Task StartDueAsync(DateTimeOffset morning, CancellationToken cancellationToken)
    {
        try
        {
            var research = registry.Actions.OfType<ResearchCompany>().Single();
            foreach (
                var company in (await runs.FollowedAsync(cancellationToken)).Where(company =>
                    company.StartedAt is not { } started || started < morning
                )
            )
            {
                await pipeline.RunAsync(research, Actor.MorningRun, new ResearchCompanyInput(company.Ticker), cancellationToken);
            }
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            LogNotStarted(error.Message);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The morning run could not start the research of followed companies: {Error}")]
    private partial void LogNotStarted(string error);
}
