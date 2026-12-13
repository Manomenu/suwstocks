using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.Time.Testing;
using Suwstocks.Twins.Api;
using Suwstocks.Twins.Perplexity;

namespace Suwstocks.Twins.Tests.Perplexity;

public sealed class PerplexityTwinTests
{
    private const string Key = "twin-tests";

    private static object AsOf(string query, string snapshot) =>
        new
        {
            query,
            max_results = 5,
            snapshot_as_of = snapshot,
        };

    [Fact]
    public async Task The_twin_keeps_every_query_it_accepted_and_answers_one_with_out_of_credits_in_it_with_payment_required()
    {
        await using var twin = RunningTwin.Start([$"--Perplexity:ApiKey={Key}"]);
        var target = new PerplexityTarget(twin.PerplexityBaseAddress, Key);

        var found = await PerplexityWire.SearchAsync(target, Key, PerplexityWire.Search("halvard customers", 10));
        var invalid = await PerplexityWire.SearchAsync(target, Key, PerplexityWire.Search("halvard rivals", 21));
        var refused = await PerplexityWire.SearchAsync(
            target,
            Key,
            PerplexityWire.Search($"halvard {PerplexityEndpoints.OutOfCredits}", 5)
        );
        using var http = new HttpClient();
        var listed = await http.GetFromJsonAsync<string[]>(
            new Uri(twin.PerplexityBaseAddress, "twin/searches"),
            TestContext.Current.CancellationToken
        ) ?? [];

        Assert.Equal(10, found.Json.GetProperty("results").GetArrayLength());
        Assert.Equal(HttpStatusCode.BadRequest, invalid.Status);
        Assert.Equal(HttpStatusCode.PaymentRequired, refused.Status);
        Assert.Equal(["halvard customers", $"halvard {PerplexityEndpoints.OutOfCredits}"], listed);
    }

    [Fact]
    public async Task A_snapshot_takes_a_time_with_its_zone_within_the_last_year_and_the_fifty_first_is_too_many()
    {
        await using var twin = RunningTwin.Start(
            [$"--Perplexity:ApiKey={Key}"],
            clock: new FakeTimeProvider(new DateTimeOffset(2026, 12, 12, 9, 0, 0, TimeSpan.Zero))
        );
        var target = new PerplexityTarget(twin.PerplexityBaseAddress, Key);

        var withoutZone = await PerplexityWire.SearchAsync(target, Key, AsOf("halvard", "2026-11-01"));
        var tooOld = await PerplexityWire.SearchAsync(target, Key, AsOf("halvard", "2024-12-01T00:00:00Z"));
        var replies = new List<PerplexityReply>();
        for (var request = 0; request <= PerplexityState.TimeMachineRequests; request++)
        {
            replies.Add(await PerplexityWire.SearchAsync(target, Key, AsOf("halvard", "2026-11-12T00:00:00+01:00")));
        }

        Assert.Equal((HttpStatusCode.BadRequest, HttpStatusCode.BadRequest), (withoutZone.Status, tooOld.Status));
        Assert.All(replies[..^1], reply => Assert.Equal(HttpStatusCode.OK, reply.Status));
        Assert.False(replies[0].Json.GetProperty("results")[0].TryGetProperty("last_updated", out _));
        Assert.Equal(HttpStatusCode.TooManyRequests, replies[^1].Status);
    }
}
