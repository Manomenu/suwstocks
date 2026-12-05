using System.Net;
using Suwstocks.Twins.Api;
using Suwstocks.Twins.Slack;

namespace Suwstocks.Twins.Tests.Slack;

public sealed class SlackTwinTests
{
    private const string Token = "twin-test-token";

    [Fact]
    [Trait("criterion", "AC-service-twin-4")]
    public async Task A_message_posted_to_the_twin_is_in_the_history_with_the_messages_the_test_seeded()
    {
        var state = new SlackState(Token)
            .AddChannel("C0SEED", "seed")
            .AddMessage("C0SEED", "seeded one")
            .AddMessage("C0SEED", "seeded two");
        await using var twin = RunningTwin.Start(state);
        var target = new SlackTarget(twin.SlackBaseAddress, Token, "C0SEED");

        var posted = await SlackWire.PostMessageAsync(target, Token, "C0SEED", "posted");
        var history = await SlackWire.HistoryAsync(target, Token, "C0SEED");

        Assert.True(posted.Ok);
        Assert.Equal(["posted", "seeded two", "seeded one"], history.HistoryTexts);
        Assert.Equal(["posted", "seeded two", "seeded one"], state.History("C0SEED").Select(message => message.Text));
    }

    [Fact]
    [Trait("criterion", "AC-service-twin-4")]
    public async Task Channels_are_separate_and_a_channel_can_be_posted_to_by_name()
    {
        var state = new SlackState(Token).AddChannel("C0ONE", "one").AddChannel("C0TWO", "two");
        await using var twin = RunningTwin.Start(state);
        var target = new SlackTarget(twin.SlackBaseAddress, Token, "C0ONE");

        var posted = await SlackWire.PostMessageAsync(target, Token, "#two", "by name");
        var one = await SlackWire.HistoryAsync(target, Token, "C0ONE");
        var two = await SlackWire.HistoryAsync(target, Token, "C0TWO");

        Assert.Equal("C0TWO", posted.Body.GetProperty("channel").GetString());
        Assert.Empty(one.HistoryTexts);
        Assert.Equal(["by name"], two.HistoryTexts);
    }

    [Fact]
    [Trait("criterion", "AC-service-twin-4")]
    public async Task Timestamps_of_one_channel_only_grow()
    {
        await using var twin = RunningTwin.Start(new SlackState(Token).AddChannel("C0TS", "ts"));
        var target = new SlackTarget(twin.SlackBaseAddress, Token, "C0TS");

        var first = await SlackWire.PostMessageAsync(target, Token, "C0TS", "a");
        var second = await SlackWire.PostMessageAsync(target, Token, "C0TS", "b");

        Assert.True(string.CompareOrdinal(second.Ts, first.Ts) > 0);
    }

    [Fact]
    [Trait("criterion", "AC-service-twin-5")]
    public async Task No_token_and_a_wrong_token_are_refused_with_the_error_strings_of_Slack_for_both_methods()
    {
        await using var twin = RunningTwin.Start(new SlackState(Token).AddChannel("C0AUTH", "auth"));
        var target = new SlackTarget(twin.SlackBaseAddress, Token, "C0AUTH");
        using var historyByPost = new HttpRequestMessage(HttpMethod.Post, new Uri(twin.SlackBaseAddress, "conversations.history"))
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string> { ["channel"] = "C0AUTH" }),
        };

        var postMissing = await SlackWire.PostMessageAsync(target, null, "C0AUTH", "x");
        var postWrong = await SlackWire.PostMessageAsync(target, "not-the-token", "C0AUTH", "x");
        var historyMissing = await SlackWire.HistoryAsync(target, null, "C0AUTH");
        var historyWrong = await SlackWire.HistoryAsync(target, "not-the-token", "C0AUTH");
        var historyByPostMissing = await SlackWire.SendAsync(historyByPost, null);

        Assert.Equal(HttpStatusCode.OK, postMissing.Status);
        Assert.False(postMissing.Ok);
        Assert.Equal("not_authed", postMissing.Error);
        Assert.Equal("invalid_auth", postWrong.Error);
        Assert.Equal("not_authed", historyMissing.Error);
        Assert.Equal("invalid_auth", historyWrong.Error);
        Assert.Equal("not_authed", historyByPostMissing.Error);
    }

    [Fact]
    [Trait("criterion", "AC-service-twin-5")]
    public async Task An_unknown_channel_is_channel_not_found_and_nothing_is_stored()
    {
        var state = new SlackState(Token).AddChannel("C0KNOWN", "known");
        await using var twin = RunningTwin.Start(state);
        var target = new SlackTarget(twin.SlackBaseAddress, Token, "C0KNOWN");

        var posted = await SlackWire.PostMessageAsync(target, Token, "C0MISSING", "lost");
        var history = await SlackWire.HistoryAsync(target, Token, "C0MISSING");

        Assert.Equal("channel_not_found", posted.Error);
        Assert.Equal("channel_not_found", history.Error);
        Assert.Empty(state.History("C0KNOWN"));
    }

    [Fact]
    [Trait("criterion", "AC-service-twin-5")]
    public async Task The_token_may_also_come_as_a_form_argument_and_an_empty_text_is_no_text()
    {
        await using var twin = RunningTwin.Start(new SlackState(Token).AddChannel("C0FORM", "form"));
        using var form = new HttpRequestMessage(HttpMethod.Post, new Uri(twin.SlackBaseAddress, "chat.postMessage"))
        {
            Content = new FormUrlEncodedContent(
                new Dictionary<string, string>
                {
                    ["token"] = Token,
                    ["channel"] = "C0FORM",
                    ["text"] = "from a form",
                }
            ),
        };
        using var empty = new HttpRequestMessage(HttpMethod.Post, new Uri(twin.SlackBaseAddress, "chat.postMessage"))
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string> { ["channel"] = "C0FORM", ["text"] = "" }),
        };

        var posted = await SlackWire.SendAsync(form, null);
        var refused = await SlackWire.SendAsync(empty, Token);

        Assert.True(posted.Ok);
        Assert.Equal("no_text", refused.Error);
    }

    [Fact]
    [Trait("criterion", "AC-service-twin-4")]
    public async Task A_channel_seeded_to_fail_answers_503_and_the_others_keep_working()
    {
        var state = new SlackState(Token).AddChannel("C0DOWN", "down").AddChannel("C0UP", "up").FailChannel("C0DOWN");
        await using var twin = RunningTwin.Start(state);
        var target = new SlackTarget(twin.SlackBaseAddress, Token, "C0UP");

        var down = await SlackWire.PostMessageAsync(target, Token, "C0DOWN", "x");
        var downHistory = await SlackWire.HistoryAsync(target, Token, "C0DOWN");
        var up = await SlackWire.PostMessageAsync(target, Token, "C0UP", "x");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, down.Status);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, downHistory.Status);
        Assert.True(up.Ok);
    }
}
