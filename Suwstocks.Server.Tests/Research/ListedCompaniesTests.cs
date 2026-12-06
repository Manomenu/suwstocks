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
        Assert.Equal(["HLVD", "KSTL", "MRRW", "QRNT", "TRNW"], await TickersAsync("inc."));
        Assert.Empty(await TickersAsync(" "));
        Assert.Empty(await TickersAsync("zzzzz"));
    }
}
