using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Npgsql;
using Suwstocks.Ontology.Companies;
using Suwstocks.Server.Research;

namespace Suwstocks.Server.Tests.Research;

public sealed class WebSearchBudgetTests(TestDatabase database)
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task What_a_research_from_yesterday_leaves_unspent_does_not_go_back_to_today()
    {
        database.SkipWhenUnavailable();
        await using var dataSource = NpgsqlDataSource.Create(TestDatabase.ConnectionString);
        var clock = new FakeTimeProvider(new DateTimeOffset(2031, 5, 6, 23, 59, 0, TimeSpan.Zero));
        using var budget = new WebSearchBudget(
            new ResearchStore(dataSource),
            Options.Create(new ResearchOptions { SearchesPerDay = 20 }),
            clock
        );

        var yesterday = await budget.TakeAsync(13, Cancellation);
        clock.Advance(TimeSpan.FromMinutes(2));
        var today = await budget.TakeAsync(15, Cancellation);
        await budget.SettleAsync(yesterday, spent: 1);
        var rest = await budget.TakeAsync(10, Cancellation);

        Assert.Equal((13, 15, 5), (yesterday.Searches, today.Searches, rest.Searches));
    }
}
