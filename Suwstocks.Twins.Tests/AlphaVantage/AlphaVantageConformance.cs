using System.Text.Json;

namespace Suwstocks.Twins.Tests.AlphaVantage;

public abstract class AlphaVantageConformance
{
    private const int BurstAttempts = 5;

    internal abstract AlphaVantageTarget Target { get; }

    private static bool IsBurstRefusal(JsonElement reply) =>
        reply.TryGetProperty("Information", out var information)
        && information.GetString()?.Contains("per second", StringComparison.Ordinal) == true;

    private async Task<JsonElement> EstimatesAsync(string symbol, string? key)
    {
        var cancellation = TestContext.Current.CancellationToken;
        var query = $"query?function=EARNINGS_ESTIMATES&symbol={symbol}" + (key is null ? "" : $"&apikey={key}");
        using var http = new HttpClient();
        for (var attempt = 1; ; attempt++)
        {
            using var document = JsonDocument.Parse(await http.GetStringAsync(new Uri(Target.BaseAddress, query), cancellation));
            var reply = document.RootElement.Clone();
            if (attempt == BurstAttempts || !IsBurstRefusal(reply))
            {
                return reply;
            }
            await Task.Delay(TimeSpan.FromSeconds(1), cancellation);
        }
    }

    [Fact]
    public async Task The_estimates_hold_the_fiscal_years_with_the_average_and_the_average_of_90_days_ago()
    {
        var reply = await EstimatesAsync(Target.Ticker, Target.Key);

        Assert.True(reply.TryGetProperty("estimates", out var estimates), reply.ToString());
        var years = estimates.EnumerateArray().Where(entry => entry.GetProperty("horizon").GetString() == "fiscal year").ToList();
        Assert.True(years.Count >= 2, reply.ToString());
        Assert.All(years, year =>
        {
            Assert.True(DateOnly.TryParse(year.GetProperty("date").GetString(), out _));
            Assert.Equal(JsonValueKind.String, year.GetProperty("eps_estimate_average").ValueKind);
            Assert.True(year.TryGetProperty("eps_estimate_average_90_days_ago", out _));
        });
    }

    [Fact]
    public async Task An_unknown_symbol_answers_an_empty_object()
    {
        var reply = await EstimatesAsync("QQQQZZ", Target.Key);

        Assert.Empty(reply.EnumerateObject());
    }

    [Fact]
    public async Task A_request_without_a_key_answers_an_error_message()
    {
        var reply = await EstimatesAsync(Target.Ticker, null);

        Assert.True(reply.TryGetProperty("Error Message", out _), reply.ToString());
    }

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
}
