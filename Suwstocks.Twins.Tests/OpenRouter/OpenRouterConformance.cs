using System.Net;
using System.Text.Json;
using Suwstocks.Twins.OpenRouter;

namespace Suwstocks.Twins.Tests.OpenRouter;

public abstract class OpenRouterConformance
{
    internal abstract OpenRouterTarget Target { get; }

    [Fact]
    public async Task A_prompt_is_answered_by_the_assistant_with_a_finish_reason_and_the_usage()
    {
        Target.Prepare(ModelTurn.Says("ok"));

        var reply = await OpenRouterWire.CompleteAsync(
            Target,
            Target.Key,
            new
            {
                model = Target.Model,
                messages = new object[]
                {
                    new { role = "system", content = "You are terse." },
                    new { role = "user", content = "Answer with the single word: ok" },
                },
            }
        );

        Assert.Equal(HttpStatusCode.OK, reply.Status);
        Assert.Equal("chat.completion", reply.Body.GetProperty("object").GetString());
        Assert.False(string.IsNullOrEmpty(reply.Body.GetProperty("id").GetString()));
        Assert.Equal("assistant", reply.Message.GetProperty("role").GetString());
        Assert.False(string.IsNullOrWhiteSpace(reply.Message.GetProperty("content").GetString()));
        Assert.Equal("stop", reply.FinishReason);
        var usage = reply.Body.GetProperty("usage");
        Assert.True(usage.GetProperty("prompt_tokens").GetInt32() > 0);
        Assert.Equal(
            usage.GetProperty("prompt_tokens").GetInt32() + usage.GetProperty("completion_tokens").GetInt32(),
            usage.GetProperty("total_tokens").GetInt32()
        );
    }

    [Fact]
    public async Task A_tool_call_comes_back_with_its_id_name_and_arguments_as_a_JSON_string_and_its_answer_is_accepted()
    {
        Target.Prepare(ModelTurn.CallsTool("find_ticker", "{\"ticker\":\"HLVD\"}"));
        var user = new
        {
            role = "user",
            content = "Call the find_ticker tool for Halvard Instruments, ticker HLVD. Do not answer in text.",
        };

        var call = await OpenRouterWire.CompleteAsync(
            Target,
            Target.Key,
            new
            {
                model = Target.Model,
                messages = new object[] { user },
                tools = new[] { OpenRouterWire.Tool("find_ticker") },
            }
        );
        var toolCall = call.Message.GetProperty("tool_calls")[0];
        Target.Prepare(ModelTurn.Says("HLVD it is."));
        var answered = await OpenRouterWire.CompleteAsync(
            Target,
            Target.Key,
            new
            {
                model = Target.Model,
                messages = new object[]
                {
                    user,
                    call.Message,
                    new
                    {
                        role = "tool",
                        tool_call_id = toolCall.GetProperty("id").GetString(),
                        content = "HLVD",
                    },
                },
                tools = new[] { OpenRouterWire.Tool("find_ticker") },
            }
        );

        Assert.Equal("tool_calls", call.FinishReason);
        Assert.Equal("function", toolCall.GetProperty("type").GetString());
        Assert.False(string.IsNullOrEmpty(toolCall.GetProperty("id").GetString()));
        Assert.Equal("find_ticker", toolCall.GetProperty("function").GetProperty("name").GetString());
        using var arguments = JsonDocument.Parse(toolCall.GetProperty("function").GetProperty("arguments").GetString() ?? "");
        Assert.Equal(JsonValueKind.Object, arguments.RootElement.ValueKind);
        Assert.Equal(HttpStatusCode.OK, answered.Status);
        Assert.Equal("assistant", answered.Message.GetProperty("role").GetString());
    }

    [Fact]
    public async Task A_missing_or_wrong_key_is_401_with_the_error_object()
    {
        var body = new { model = Target.Model, messages = new[] { new { role = "user", content = "hi" } } };

        var missing = await OpenRouterWire.CompleteAsync(Target, null, body);
        var wrong = await OpenRouterWire.CompleteAsync(Target, "sk-or-v1-conformance-wrong-key", body);

        Assert.Equal(HttpStatusCode.Unauthorized, missing.Status);
        Assert.Equal(401, missing.ErrorCode);
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.Status);
        Assert.Equal(401, wrong.ErrorCode);
        Assert.False(string.IsNullOrEmpty(wrong.Body.GetProperty("error").GetProperty("message").GetString()));
    }

    [Fact]
    public async Task An_unknown_model_is_400_with_the_error_object()
    {
        var reply = await OpenRouterWire.CompleteAsync(
            Target,
            Target.Key,
            new { model = "suwstocks-conformance/no-such-model", messages = new[] { new { role = "user", content = "hi" } } }
        );

        Assert.Equal(HttpStatusCode.BadRequest, reply.Status);
        Assert.Equal(400, reply.ErrorCode);
    }

    [Fact]
    public async Task A_tool_message_that_answers_no_tool_call_is_400()
    {
        var reply = await OpenRouterWire.CompleteAsync(
            Target,
            Target.Key,
            new
            {
                model = Target.Model,
                messages = new object[]
                {
                    new { role = "user", content = "hi" },
                    new
                    {
                        role = "tool",
                        tool_call_id = "call_conformance_missing",
                        content = "HLVD",
                    },
                },
                tools = new[] { OpenRouterWire.Tool("find_ticker") },
            }
        );

        Assert.Equal(HttpStatusCode.BadRequest, reply.Status);
        Assert.Equal(400, reply.ErrorCode);
    }

    [Fact]
    public async Task The_model_list_prices_Opus_per_token_per_cached_token_and_per_web_search()
    {
        using var http = new HttpClient();

        using var listed = JsonDocument.Parse(
            await http.GetStringAsync(new Uri(Target.BaseAddress, "models"), TestContext.Current.CancellationToken)
        );

        var opus = listed
            .RootElement.GetProperty("data")
            .EnumerateArray()
            .Single(model => model.GetProperty("id").GetString() == "anthropic/claude-opus-5.5");
        var pricing = opus.GetProperty("pricing");
        foreach (var price in new[] { "prompt", "completion", "web_search", "input_cache_read", "input_cache_write" })
        {
            Assert.True(
                decimal.Parse(pricing.GetProperty(price).GetString() ?? "", System.Globalization.CultureInfo.InvariantCulture) > 0,
                price
            );
        }
    }
}
