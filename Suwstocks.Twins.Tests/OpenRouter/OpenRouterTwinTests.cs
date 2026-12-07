using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Suwstocks.Twins.Api;
using Suwstocks.Twins.OpenRouter;

namespace Suwstocks.Twins.Tests.OpenRouter;

public sealed class OpenRouterTwinTests
{
    private const string Key = "twin-test-key";
    private const string Model = "vendor/model";

    private static object Ask(string text) => new { model = Model, messages = new[] { new { role = "user", content = text } } };

    [Fact]
    [Trait("criterion", "AC-service-twin-4")]
    public async Task Scripted_turns_are_answered_in_order_and_every_request_is_recorded()
    {
        var state = new OpenRouterState(Key, [Model]).Script(
            ModelTurn.CallsTool("find_ticker", "{\"ticker\":\"HLVD\"}"),
            ModelTurn.Says("second"),
            ModelTurn.Fails(429, "Rate limit exceeded")
        );
        await using var twin = RunningTwin.Start(state);
        var target = new OpenRouterTarget(twin.OpenRouterBaseAddress, Key, Model, _ => { });

        var first = await OpenRouterWire.CompleteAsync(target, Key, Ask("one"));
        var second = await OpenRouterWire.CompleteAsync(target, Key, Ask("two"));
        var third = await OpenRouterWire.CompleteAsync(target, Key, Ask("three"));

        Assert.Equal("tool_calls", first.FinishReason);
        Assert.Equal("second", second.Message.GetProperty("content").GetString());
        Assert.Equal(HttpStatusCode.TooManyRequests, third.Status);
        Assert.Equal(429, third.ErrorCode);
        Assert.Equal(["one", "two", "three"], state.Received.Select(request => request.Messages[0].GetProperty("content").GetString()));
        Assert.All(state.Received, request => Assert.Equal(Model, request.Model));
    }

    [Fact]
    public async Task A_turn_scripted_for_a_company_waits_for_a_request_about_it_while_others_get_the_unscripted_answer()
    {
        var state = new OpenRouterState(Key, [Model]).Script(ModelTurn.Says("for QRNT") with { Company = "QRNT" });
        await using var twin = RunningTwin.Start(state);
        var target = new OpenRouterTarget(twin.OpenRouterBaseAddress, Key, Model, _ => { });

        var other = await OpenRouterWire.CompleteAsync(target, Key, Ask("Research Halvard (HLVD)."));
        var meant = await OpenRouterWire.CompleteAsync(target, Key, Ask("Research Quarant (QRNT)."));

        Assert.NotEqual("for QRNT", other.Message.GetProperty("content").GetString());
        Assert.Equal("for QRNT", meant.Message.GetProperty("content").GetString());
    }

    [Fact]
    [Trait("criterion", "AC-service-twin-4")]
    public async Task The_local_stack_scripts_the_twin_and_reads_what_it_received_over_HTTP()
    {
        await using var twin = RunningTwin.Start(new OpenRouterState(Key, [Model]));
        var target = new OpenRouterTarget(twin.OpenRouterBaseAddress, Key, Model, _ => { });
        using var http = new HttpClient();
        var cancel = TestContext.Current.CancellationToken;

        using var scripted = await http.PostAsJsonAsync(
            new Uri(twin.OpenRouterBaseAddress, "../../twin/script"),
            new object[]
            {
                new { kind = "Refuses", text = "No." },
                new { kind = "CallsTools", calls = new[] { new { name = "find_ticker", arguments = "{not json" } } },
            },
            cancel
        );
        var refused = await OpenRouterWire.CompleteAsync(target, Key, Ask("one"));
        var malformed = await OpenRouterWire.CompleteAsync(target, Key, Ask("two"));
        var received = await http.GetFromJsonAsync<JsonElement[]>(new Uri(twin.OpenRouterBaseAddress, "../../twin/requests"), cancel);

        Assert.Equal(HttpStatusCode.NoContent, scripted.StatusCode);
        Assert.Equal("content_filter", refused.FinishReason);
        Assert.Equal("No.", refused.Message.GetProperty("refusal").GetString());
        Assert.Equal(
            "{not json",
            malformed.Message.GetProperty("tool_calls")[0].GetProperty("function").GetProperty("arguments").GetString()
        );
        Assert.Equal(2, received?.Length);
    }

    [Fact]
    [Trait("criterion", "AC-service-twin-4")]
    public async Task With_nothing_scripted_the_twin_answers_that_nothing_is_scripted()
    {
        await using var twin = RunningTwin.Start(new OpenRouterState(Key, [Model]));
        var target = new OpenRouterTarget(twin.OpenRouterBaseAddress, Key, Model, _ => { });

        var reply = await OpenRouterWire.CompleteAsync(target, Key, Ask("anything"));

        Assert.Equal("stop", reply.FinishReason);
        Assert.Contains("nothing scripted", reply.Message.GetProperty("content").GetString(), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("criterion", "AC-service-twin-5")]
    public async Task Keys_models_and_tool_messages_are_refused_as_OpenRouter_refuses_them_and_a_refusal_consumes_no_turn()
    {
        var state = new OpenRouterState(Key, [Model]).Script(ModelTurn.Says("kept"));
        await using var twin = RunningTwin.Start(state);
        var target = new OpenRouterTarget(twin.OpenRouterBaseAddress, Key, Model, _ => { });

        var missing = await OpenRouterWire.CompleteAsync(target, null, Ask("x"));
        var wrong = await OpenRouterWire.CompleteAsync(target, "wrong", Ask("x"));
        var unknownModel = await OpenRouterWire.CompleteAsync(
            target,
            Key,
            new { model = "nosuch/model", messages = new[] { new { role = "user", content = "x" } } }
        );
        var noMessages = await OpenRouterWire.CompleteAsync(target, Key, new { model = Model, messages = Array.Empty<object>() });
        var orphanTool = await OpenRouterWire.CompleteAsync(
            target,
            Key,
            new { model = Model, messages = new[] { new { role = "tool", content = "x" } } }
        );
        var kept = await OpenRouterWire.CompleteAsync(target, Key, Ask("x"));

        Assert.Equal(
            [401, 401, 400, 400, 400],
            new[] { missing, wrong, unknownModel, noMessages, orphanTool }.Select(reply => reply.ErrorCode)
        );
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.Status);
        Assert.Equal(HttpStatusCode.BadRequest, unknownModel.Status);
        Assert.Equal("kept", kept.Message.GetProperty("content").GetString());
        Assert.Single(state.Received);
    }

    [Fact]
    [Trait("criterion", "AC-service-twin-5")]
    public async Task A_failure_during_generation_is_200_with_only_an_error_object()
    {
        await using var twin = RunningTwin.Start(
            new OpenRouterState(Key, [Model]).Script(ModelTurn.FailsDuringGeneration("Provider returned error"))
        );
        var target = new OpenRouterTarget(twin.OpenRouterBaseAddress, Key, Model, _ => { });

        var reply = await OpenRouterWire.CompleteAsync(target, Key, Ask("x"));

        Assert.Equal(HttpStatusCode.OK, reply.Status);
        Assert.Equal("Provider returned error", reply.Body.GetProperty("error").GetProperty("message").GetString());
        Assert.False(reply.Body.TryGetProperty("choices", out _));
    }
}
