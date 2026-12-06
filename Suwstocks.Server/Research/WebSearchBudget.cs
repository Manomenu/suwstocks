using Microsoft.Extensions.Options;
using Suwstocks.Ontology.Companies;

namespace Suwstocks.Server.Research;

internal sealed class WebSearchBudget(ResearchStore runs, IOptions<ResearchOptions> options, TimeProvider clock) : IDisposable
{
    private readonly SemaphoreSlim turn = new(1, 1);
    private DateOnly? day;
    private int taken;

    public async Task<int> TakeAsync(int wanted, CancellationToken cancellationToken)
    {
        await turn.WaitAsync(cancellationToken);
        try
        {
            var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
            if (day != today)
            {
                day = today;
                taken = await runs.SearchesOnAsync(today, cancellationToken);
            }
            var granted = Math.Clamp(options.Value.SearchesPerDay - taken, 0, wanted);
            taken += granted;
            return granted;
        }
        finally
        {
            turn.Release();
        }
    }

    public async Task SettleAsync(int granted, int spent, CancellationToken cancellationToken)
    {
        await turn.WaitAsync(cancellationToken);
        try
        {
            taken = Math.Max(0, taken + spent - granted);
        }
        finally
        {
            turn.Release();
        }
    }

    public void Dispose() => turn.Dispose();
}
