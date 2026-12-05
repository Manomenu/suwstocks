using System.Net;

namespace Suwstocks.Twins.Tests.Slack;

public abstract class SlackConformance
{
    internal abstract SlackTarget Target { get; }

    [Fact]
    public async Task Posting_a_message_answers_ok_with_the_channel_the_message_and_a_timestamp()
    {
        var text = $"conformance {Guid.NewGuid():N}";

        var reply = await SlackWire.PostMessageAsync(Target, Target.Token, Target.Channel, text);

        Assert.Equal(HttpStatusCode.OK, reply.Status);
        Assert.True(reply.Ok);
        Assert.Equal(Target.Channel, reply.Body.GetProperty("channel").GetString());
        Assert.Matches(@"^\d+\.\d{6}$", reply.Ts);
        Assert.Equal(text, reply.Body.GetProperty("message").GetProperty("text").GetString());
        Assert.Equal(reply.Ts, reply.Body.GetProperty("message").GetProperty("ts").GetString());
    }

    [Fact]
    public async Task A_posted_message_is_in_the_history_of_the_channel_newest_first()
    {
        var first = $"conformance first {Guid.NewGuid():N}";
        var second = $"conformance second {Guid.NewGuid():N}";
        await SlackWire.PostMessageAsync(Target, Target.Token, Target.Channel, first);
        await SlackWire.PostMessageAsync(Target, Target.Token, Target.Channel, second);

        var history = await SlackWire.HistoryAsync(Target, Target.Token, Target.Channel);

        Assert.True(history.Ok);
        var texts = history.HistoryTexts.ToList();
        Assert.True(texts.IndexOf(second) >= 0 && texts.IndexOf(second) < texts.IndexOf(first), string.Join(" | ", texts));
        Assert.True(history.Body.TryGetProperty("has_more", out _));
    }

    [Fact]
    public async Task An_unknown_channel_is_channel_not_found_for_posting_and_for_history()
    {
        var posted = await SlackWire.PostMessageAsync(Target, Target.Token, "C0NOSUCH000", "conformance");
        var history = await SlackWire.HistoryAsync(Target, Target.Token, "C0NOSUCH000");

        Assert.False(posted.Ok);
        Assert.Equal("channel_not_found", posted.Error);
        Assert.False(history.Ok);
        Assert.Equal("channel_not_found", history.Error);
    }

    [Fact]
    public async Task A_wrong_token_is_invalid_auth()
    {
        var posted = await SlackWire.PostMessageAsync(Target, "xoxb-conformance-wrong-token", Target.Channel, "conformance");
        var history = await SlackWire.HistoryAsync(Target, "xoxb-conformance-wrong-token", Target.Channel);

        Assert.Equal("invalid_auth", posted.Error);
        Assert.Equal("invalid_auth", history.Error);
    }

    [Fact]
    public async Task A_missing_token_is_not_authed()
    {
        var posted = await SlackWire.PostMessageAsync(Target, null, Target.Channel, "conformance");
        var history = await SlackWire.HistoryAsync(Target, null, Target.Channel);

        Assert.Equal("not_authed", posted.Error);
        Assert.Equal("not_authed", history.Error);
    }
}
