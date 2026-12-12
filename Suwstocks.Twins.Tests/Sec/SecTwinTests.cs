using System.Net;
using Microsoft.Extensions.Time.Testing;
using Suwstocks.Twins.Api;
using Suwstocks.Twins.Sec;

namespace Suwstocks.Twins.Tests.Sec;

public sealed class SecTwinTests
{
    private const string UserAgent = "Suwstocks twin tests";

    [Fact]
    public void Every_sample_submissions_file_has_its_company_in_the_ticker_list()
    {
        var samples = System.IO.Path.Combine(RepositoryRoot.Path, "Suwstocks.Twins", "Sec", "Samples");
        using var tickers = System.Text.Json.JsonDocument.Parse(
            File.ReadAllText(System.IO.Path.Combine(samples, "www", "files", "company_tickers.json"))
        );
        var listed = tickers.RootElement.EnumerateObject().Select(entry => entry.Value.GetProperty("cik_str").GetInt32()).ToHashSet();
        var unlisted = Directory
            .GetFiles(System.IO.Path.Combine(samples, "data", "submissions"), "CIK*.json")
            .Select(file =>
                int.Parse(System.IO.Path.GetFileNameWithoutExtension(file)[3..], System.Globalization.CultureInfo.InvariantCulture)
            )
            .Where(cik => !listed.Contains(cik))
            .ToList();

        Assert.Empty(unlisted);
    }

    [Fact]
    [Trait("criterion", "AC-service-twin-4")]
    public async Task Every_sample_company_has_its_submissions_and_every_filing_listed_there_has_its_document()
    {
        await using var twin = RunningTwin.Start(["--Sec:RequestsPerSecond=0"]);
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

    [Fact]
    [Trait("criterion", "AC-service-twin-12")]
    public async Task More_than_ten_requests_in_a_second_get_the_rate_page_for_ten_minutes_as_the_SEC_does()
    {
        var clock = new FakeTimeProvider();
        await using var twin = RunningTwin.Start([], clock: clock);
        var target = new SecTarget(twin.SecBaseAddress, twin.SecDataAddress, UserAgent, "HLVD", 9000001);

        List<HttpStatusCode> withinTheLimit = [];
        for (var request = 0; request < 20; request++)
        {
            withinTheLimit.Add((await SecWire.TickersAsync(target, UserAgent)).Status);
            clock.Advance(TimeSpan.FromMilliseconds(100));
        }
        clock.Advance(TimeSpan.FromSeconds(1));
        List<HttpStatusCode> inOneInstant = [];
        for (var request = 0; request < 11; request++)
        {
            inOneInstant.Add((await SecWire.TickersAsync(target, UserAgent)).Status);
        }
        clock.Advance(SecState.Block - TimeSpan.FromSeconds(1));
        var stillBlocked = await SecWire.TickersAsync(target, UserAgent);
        clock.Advance(TimeSpan.FromSeconds(1));
        var released = await SecWire.TickersAsync(target, UserAgent);

        Assert.All(withinTheLimit, status => Assert.Equal(HttpStatusCode.OK, status));
        Assert.All(inOneInstant[..10], status => Assert.Equal(HttpStatusCode.OK, status));
        Assert.Equal(HttpStatusCode.Forbidden, inOneInstant[10]);
        Assert.Contains("Request Rate Threshold Exceeded", stillBlocked.Text, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.OK, released.Status);
    }

    [Fact]
    [Trait("criterion", "AC-service-twin-4")]
    public async Task A_burst_over_the_limit_does_not_lift_a_throttle()
    {
        var clock = new FakeTimeProvider();
        await using var twin = RunningTwin.Start([], clock: clock);
        var target = new SecTarget(twin.SecBaseAddress, twin.SecDataAddress, UserAgent, "HLVD", 9000001);

        twin.Sec.Throttle();
        for (var request = 0; request < 11; request++)
        {
            await SecWire.TickersAsync(target, UserAgent);
        }
        clock.Advance(SecState.Block);
        var afterTheBlock = await SecWire.TickersAsync(target, UserAgent);

        Assert.Equal(HttpStatusCode.Forbidden, afterTheBlock.Status);
    }
}
