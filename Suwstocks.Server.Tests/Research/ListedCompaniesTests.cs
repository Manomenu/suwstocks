using System.Net.Http.Json;
using Suwstocks.Server.Research;

namespace Suwstocks.Server.Tests.Research;

public sealed class ListedCompaniesTests(TestDatabase database, ClassServer server) : IClassFixture<ClassServer>
{
    private async Task<string[]> TickersAsync(string query)
    {
        using var client = server.App.CreateClient();
        var found = await client.GetFromJsonAsync<ListedCompany[]>(
            $"/api/listed-companies/?query={Uri.EscapeDataString(query)}",
            TestContext.Current.CancellationToken
        );
        return [.. (found ?? []).Select(company => company.Ticker)];
    }

    [Fact]
    public async Task A_name_or_a_ticker_finds_a_listed_company_with_the_exact_ticker_first()
    {
        database.SkipWhenUnavailable();

        Assert.Equal(["KSTL"], await TickersAsync("Kestrel"));
        Assert.Equal(["KSTL"], await TickersAsync("kstl"));
        Assert.Equal(["TRNW", "HLVD", "KSTL"], await TickersAsync("tr"));
        Assert.Equal(["BRNK", "CNDR", "HLVD", "KSTL", "MRRW", "QRNT", "TRNW", "YRLN"], await TickersAsync("inc."));
        Assert.Empty(await TickersAsync(" "));
        Assert.Empty(await TickersAsync("zzzzz"));
    }

    [Fact]
    public async Task Searches_that_start_together_fetch_the_list_once_and_a_refusal_is_not_fetched_again_at_once()
    {
        database.SkipWhenUnavailable();
        await using var app = new TestApp();
        using var client = app.CreateClient();
        await using var refusing = new TestApp();
        refusing.Twin.Sec.Throttle();
        using var refused = refusing.CreateClient();
        var cancellationToken = TestContext.Current.CancellationToken;

        await Task.WhenAll(
            Enumerable
                .Range(1, 5)
                .Select(length => client.GetAsync($"/api/listed-companies/?query={"velmora"[..length]}", cancellationToken))
        );
        await refused.GetAsync("/api/listed-companies/?query=v", cancellationToken);
        await refused.GetAsync("/api/listed-companies/?query=ve", cancellationToken);

        Assert.Equal(1, app.Twin.Sec.RequestCount);
        Assert.Equal(1, refusing.Twin.Sec.RequestCount);
    }
}
