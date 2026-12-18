using System.Text.Json;

namespace Suwstocks.Twins.Tests.AlphaVantage;

public abstract class AlphaVantageConformance
{
    private static readonly string[] NumberFields =
    [
        "revenue_estimate_average",
        "revenue_estimate_low",
        "revenue_estimate_high",
        "eps_estimate_average",
        "eps_estimate_analyst_count",
    ];

    internal abstract AlphaVantageTarget Target { get; }

    [Fact]
    public async Task The_transcript_of_a_quarter_is_a_list_of_statements_each_with_a_speaker_a_title_and_its_words()
    {
        var reply = await AlphaVantageWire.TranscriptAsync(Target, Target.Ticker, Target.Quarter, Target.Key);

        Assert.Equal(Target.Quarter, reply.GetProperty("quarter").GetString());
        var statements = reply.GetProperty("transcript").EnumerateArray().ToList();
        Assert.NotEmpty(statements);
        Assert.All(statements, statement =>
        {
            Assert.Equal(JsonValueKind.String, statement.GetProperty("speaker").ValueKind);
            Assert.Equal(JsonValueKind.String, statement.GetProperty("title").ValueKind);
            Assert.False(string.IsNullOrWhiteSpace(statement.GetProperty("content").GetString()));
        });
    }

    [Fact]
    public async Task The_estimates_are_periods_each_with_its_end_its_horizon_and_revenue_and_earnings_per_share_as_numbers_in_text()
    {
        var reply = await AlphaVantageWire.EstimatesAsync(Target, Target.Ticker, Target.Key);

        var estimates = reply.GetProperty("estimates").EnumerateArray().ToList();
        Assert.Contains(estimates, estimate => estimate.GetProperty("horizon").GetString() == "fiscal year");
        Assert.Contains(estimates, estimate => estimate.GetProperty("horizon").GetString() == "fiscal quarter");
        Assert.All(estimates, estimate =>
        {
            Assert.True(
                DateOnly.TryParse(estimate.GetProperty("date").GetString(), System.Globalization.CultureInfo.InvariantCulture, out _)
            );
            foreach (var field in NumberFields)
            {
                Assert.True(
                    decimal.TryParse(estimate.GetProperty(field).GetString(), System.Globalization.CultureInfo.InvariantCulture, out _),
                    field
                );
            }
        });
    }
}
