using System.Data.Common;
using System.Threading.Channels;
using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Companies;

namespace Suwstocks.Server.Research;

internal sealed partial class ResearchWorker : BackgroundService
{
    private readonly Channel<JournalEntry> requested = Channel.CreateUnbounded<JournalEntry>();
    private readonly ActionPipeline pipeline;
    private readonly ActionRegistry registry;
    private readonly ResearchStore runs;
    private readonly IServiceScopeFactory scopes;
    private readonly ILogger<ResearchWorker> logger;

    public ResearchWorker(
        ActionPipeline pipeline,
        ActionRegistry registry,
        ResearchStore runs,
        IServiceScopeFactory scopes,
        ILogger<ResearchWorker> logger
    )
    {
        this.pipeline = pipeline;
        this.registry = registry;
        this.runs = runs;
        this.scopes = scopes;
        this.logger = logger;
        pipeline.Ran += OnRan;
    }

    public override async Task StartAsync(CancellationToken cancellationToken)
    {
        await EndInterruptedAsync(cancellationToken);
        await base.StartAsync(cancellationToken);
    }

    public override void Dispose()
    {
        pipeline.Ran -= OnRan;
        base.Dispose();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        List<Task> going = [];
        try
        {
            await foreach (var entry in requested.Reader.ReadAllAsync(stoppingToken))
            {
                if (Ticker.Parse(entry.Company) is { } ticker && entry.Subject is { Kind: JournalSubjectKind.ResearchRun } run)
                {
                    going.RemoveAll(task => task.IsCompleted);
                    going.Add(Task.Run(() => ResearchAsync(ticker, run.Id, stoppingToken), stoppingToken));
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            going.RemoveAll(run => run.IsCompleted);
            LogStopping(going.Count);
        }
    }

    private void OnRan(object? sender, ActionRanEventArgs ran)
    {
        if (ran.Entry.Action == ActionName.ResearchCompany)
        {
            requested.Writer.TryWrite(ran.Entry);
        }
    }

    private async Task ResearchAsync(Ticker ticker, long run, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        try
        {
            await scope.ServiceProvider.GetRequiredService<Researcher>().RunAsync(ticker, run, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            LogInterrupted(ticker.Value);
        }
    }

    private async Task EndInterruptedAsync(CancellationToken cancellationToken)
    {
        try
        {
            foreach (var run in (await runs.LatestAsync(cancellationToken)).Where(run => run.State == ResearchState.Running))
            {
                await Researcher.FinishAsync(
                    pipeline,
                    registry,
                    run.Id,
                    ResearchEnd.Failed(ResearchFailure.Interrupted),
                    new ResearchTally(),
                    cancellationToken
                );
            }
        }
        catch (DbException error)
        {
            LogNoDatabase(error.Message);
        }
    }

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "The server stops while {Count} research runs go; they end as interrupted at the next start"
    )]
    private partial void LogStopping(int count);

    [LoggerMessage(Level = LogLevel.Information, Message = "The research of {Ticker} was cancelled as the server stops")]
    private partial void LogInterrupted(string ticker);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Research runs left from the last start could not be ended: {Error}")]
    private partial void LogNoDatabase(string error);
}
