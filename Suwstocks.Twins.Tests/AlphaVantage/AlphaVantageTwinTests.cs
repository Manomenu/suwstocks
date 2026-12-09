using Microsoft.Extensions.Time.Testing;
using Suwstocks.Twins.Api;

namespace Suwstocks.Twins.Tests.AlphaVantage;

public sealed class AlphaVantageTwinTests
{
    [Fact]
    public async Task The_twenty_sixth_request_of_a_day_is_told_the_daily_limit_and_the_next_day_is_answered_again()
    {
        var clock = new FakeTimeProvider();
        await using var twin = RunningTwin.Start([], clock: clock);
        var target = new AlphaVantageTarget(twin.AlphaVantageBaseAddress, "twin-tests", "HLVD", "2026Q3");

        for (var request = 0; request < 25; request++)
        {
            await AlphaVantageWire.TranscriptAsync(target, "HLVD", "2026Q3", target.Key);
        }
        var over = await AlphaVantageWire.TranscriptAsync(target, "HLVD", "2026Q3", target.Key);
        clock.Advance(TimeSpan.FromDays(1));
        var nextDay = await AlphaVantageWire.TranscriptAsync(target, "HLVD", "2026Q3", target.Key);

        Assert.Contains("25 requests per day", over.GetProperty("Information").GetString(), StringComparison.Ordinal);
        Assert.NotEmpty(nextDay.GetProperty("transcript").EnumerateArray());
    }

    [Fact]
    public async Task Without_a_key_the_twin_answers_an_error_message_and_another_quarter_has_no_statements()
    {
        await using var twin = RunningTwin.Start([]);
        var target = new AlphaVantageTarget(twin.AlphaVantageBaseAddress, "twin-tests", "HLVD", "2026Q3");

        var noKey = await AlphaVantageWire.TranscriptAsync(target, "HLVD", "2026Q3", null);
        var noCall = await AlphaVantageWire.TranscriptAsync(target, "HLVD", "2019Q1", target.Key);

        Assert.Contains("apikey", noKey.GetProperty("Error Message").GetString(), StringComparison.Ordinal);
        Assert.Empty(noCall.GetProperty("transcript").EnumerateArray());
    }
}
