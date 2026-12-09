using System.Text.Json;

namespace Suwstocks.Twins.Tests.AlphaVantage;

public abstract class AlphaVantageConformance
{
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
}
