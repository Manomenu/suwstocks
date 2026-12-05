using System.Net;
using Suwstocks.Twins.Api;

namespace Suwstocks.Twins.Tests.Sec;

public sealed class SecTwinTests
{
    private const string UserAgent = "Suwstocks twin tests";

    [Fact]
    [Trait("criterion", "AC-service-twin-4")]
    public async Task Every_sample_company_has_its_submissions_and_every_filing_listed_there_has_its_document()
    {
        await using var twin = RunningTwin.Start([]);
        var target = new SecTarget(twin.SecBaseAddress, twin.SecDataAddress, UserAgent, "", 0);

        var tickers = (await SecWire.TickersAsync(target, UserAgent)).Json.EnumerateObject().Select(entry => entry.Value).ToList();
        var missing = new List<string>();
        foreach (var row in tickers)
        {
            var cik = row.GetProperty("cik_str").GetInt32();
            var submissions = await SecWire.SubmissionsAsync(
                target,
                cik.ToString("D10", System.Globalization.CultureInfo.InvariantCulture)
            );
            if (submissions.Status != HttpStatusCode.OK)
            {
                missing.Add($"submissions of {cik}");
                continue;
            }
            var recent = submissions.Json.GetProperty("filings").GetProperty("recent");
            for (var index = 0; index < recent.GetProperty("accessionNumber").GetArrayLength(); index++)
            {
                var accession = recent.GetProperty("accessionNumber")[index].GetString() ?? "";
                var document = recent.GetProperty("primaryDocument")[index].GetString() ?? "";
                if ((await SecWire.DocumentAsync(target, cik, accession, document)).Status != HttpStatusCode.OK)
                {
                    missing.Add($"{accession}/{document}");
                }
            }
        }

        Assert.NotEmpty(tickers);
        Assert.Empty(missing);
    }

    [Fact]
    [Trait("criterion", "AC-service-twin-4")]
    public async Task A_throttled_twin_refuses_every_request_with_the_rate_page_as_the_SEC_does()
    {
        await using var twin = RunningTwin.Start([]);
        var target = new SecTarget(twin.SecBaseAddress, twin.SecDataAddress, UserAgent, "HLVD", 9000001);
        var before = await SecWire.TickersAsync(target, UserAgent);

        twin.Sec.Throttle();
        var after = await SecWire.TickersAsync(target, UserAgent);
        var facts = await SecWire.FactsAsync(target, target.PaddedCik);

        Assert.Equal(HttpStatusCode.OK, before.Status);
        Assert.Equal(HttpStatusCode.Forbidden, after.Status);
        Assert.Contains("Request Rate Threshold Exceeded", after.Text, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Forbidden, facts.Status);
        Assert.Equal(3, twin.Sec.RequestCount);
    }

    [Fact]
    [Trait("criterion", "AC-service-twin-5")]
    public async Task A_missing_user_agent_is_the_undeclared_tool_page_and_an_unknown_path_is_404_on_both_hosts()
    {
        await using var twin = RunningTwin.Start([]);
        var target = new SecTarget(twin.SecBaseAddress, twin.SecDataAddress, UserAgent, "HLVD", 9000001);

        var undeclared = await SecWire.TickersAsync(target, " ");
        var noFacts = await SecWire.FactsAsync(target, "0009000002");
        var noDocument = await SecWire.DocumentAsync(target, 9000001, "0009000001-26-000099", "missing.htm");

        Assert.Equal(HttpStatusCode.Forbidden, undeclared.Status);
        Assert.Contains("Undeclared Automated Tool", undeclared.Text, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.NotFound, noFacts.Status);
        Assert.Equal(HttpStatusCode.NotFound, noDocument.Status);
    }
}
