using System.Threading.Channels;
using Microsoft.Extensions.Options;
using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Basics;
using Suwstocks.Ontology.Companies;

namespace Suwstocks.Server.Basics;

internal sealed partial class BasicsWatcher : BackgroundService
{
    public static readonly TimeSpan RetryAfterInterruption = TimeSpan.FromDays(1);

    private readonly Channel<Ticker> due = Channel.CreateUnbounded<Ticker>();
    private readonly HashSet<string> waiting = [];
    private readonly Lock gate = new();
    private readonly ActionPipeline pipeline;
    private readonly CompanyStore companies;
    private readonly BasicsStore store;
    private readonly IssuanceBreakpointsSource breakpoints;
    private readonly IServiceScopeFactory scopes;
    private readonly IOptions<BasicsOptions> options;
    private readonly TimeProvider clock;
    private readonly ILogger<BasicsWatcher> logger;

    public BasicsWatcher(
        ActionPipeline pipeline,
        CompanyStore companies,
        BasicsStore store,
        IssuanceBreakpointsSource breakpoints,
        IServiceScopeFactory scopes,
        IOptions<BasicsOptions> options,
        TimeProvider clock,
        ILogger<BasicsWatcher> logger
    )
    {
        this.pipeline = pipeline;
        this.companies = companies;
        this.store = store;
        this.breakpoints = breakpoints;
        this.scopes = scopes;
        this.options = options;
        this.clock = clock;
        this.logger = logger;
        pipeline.Ran += OnRan;
    }

    public override void Dispose()
    {
        pipeline.Ran -= OnRan;
        base.Dispose();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Enabled)
        {
            return;
        }
        await GuardedAsync(() => breakpoints.LoadAsync(stoppingToken), "the saved NYSE breakpoints");
        await Task.WhenAll(CheckDueAsync(stoppingToken), WatchAsync(stoppingToken), EnsureBreakpointsAsync(stoppingToken));
    }

    private void OnRan(object? sender, ActionRanEventArgs ran)
    {
        if (ran.Entry.Action is ActionName.AddCompany or ActionName.StartFollowingCompany && Ticker.Parse(ran.Entry.Company) is { } ticker)
        {
            Enqueue(ticker);
        }
    }

    private void Enqueue(Ticker ticker)
    {
        lock (gate)
        {
            if (waiting.Add(ticker.Value))
            {
                due.Writer.TryWrite(ticker);
            }
        }
    }

    private async Task CheckDueAsync(CancellationToken stoppingToken)
    {
        try
        {
            await foreach (var ticker in due.Reader.ReadAllAsync(stoppingToken))
            {
                await GuardedAsync(
                    async () =>
                    {
                        await using var scope = scopes.CreateAsyncScope();
                        await scope.ServiceProvider.GetRequiredService<BasicsChecker>().CheckAsync(ticker, stoppingToken);
                    },
                    ticker.Value
                );
                lock (gate)
                {
                    waiting.Remove(ticker.Value);
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
    }

    private async Task EnsureBreakpointsAsync(CancellationToken stoppingToken)
    {
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                await GuardedAsync(
                    async () =>
                    {
                        if (await breakpoints.EnsureAsync(stoppingToken))
                        {
                            await FindDueAsync(stoppingToken);
                        }
                    },
                    "the NYSE breakpoints"
                );
                await Task.Delay(options.Value.Interval, clock, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
    }

    private async Task WatchAsync(CancellationToken stoppingToken)
    {
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                await GuardedAsync(() => FindDueAsync(stoppingToken), "the followed companies");
                await Task.Delay(options.Value.Interval, clock, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
    }

    private async Task FindDueAsync(CancellationToken cancellationToken)
    {
        var states = (await store.StatesAsync(cancellationToken)).ToDictionary(state => state.Ticker);
        await using var scope = scopes.CreateAsyncScope();
        var checker = scope.ServiceProvider.GetRequiredService<BasicsChecker>();
        var listed = await checker.ListedAsync(cancellationToken);
        foreach (var company in (await companies.ListAsync(cancellationToken)).Where(company => company.Followed))
        {
            if (Ticker.Parse(company.Ticker) is not { } ticker)
            {
                continue;
            }
            var state = states.GetValueOrDefault(ticker.Value);
            if (
                IsStale(state, breakpoints.Current?.ComputedOn, clock.GetUtcNow())
                || (
                    (await checker.LatestReportAsync(ticker, listed, cancellationToken))?.Accession is { } latest && latest != state?.Filing
                )
            )
            {
                Enqueue(ticker);
            }
        }
    }

    internal static bool IsStale(BasicsState? state, DateOnly? breakpointsOn, DateTimeOffset now) =>
        state is null
        || !Enum.GetValues<BasicsRule>().All(state.Answered.Contains)
        || state.BreakpointsOn != breakpointsOn
        || (state.Interrupted && now - state.CheckedAt >= RetryAfterInterruption);

    private async Task GuardedAsync(Func<Task> work, string what)
    {
        try
        {
            await work();
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            LogFailed(what, error.Message);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The basics check of {What} failed: {Error}")]
    private partial void LogFailed(string what, string error);
}
