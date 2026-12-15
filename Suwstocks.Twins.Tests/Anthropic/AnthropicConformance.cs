using System.Net;
using System.Text.Json;
using Suwstocks.Twins.OpenRouter;

namespace Suwstocks.Twins.Tests.Anthropic;

public abstract class AnthropicConformance
{
    private const int ReplyTokens = 2048;
    private static readonly string[] NullableObject = ["object", "null"];
    private const string ToolChanges = "inline-tools-2026-09-15";
    private const string EffortChanges = "mid-conversation-output-config-2026-07-01";

    internal abstract AnthropicTarget Target { get; }

    private object Asked(params object[] messages) =>
        new
        {
            model = Target.Model,
            max_tokens = ReplyTokens,
            output_config = new { effort = "low" },
            tools = new[] { AnthropicWire.Tool("find_ticker") },
            messages,
        };

    [Fact]
    public async Task A_prompt_is_answered_with_a_stop_reason_and_the_usage_with_its_cache_counts()
    {
        Target.Prepare(ModelTurn.Says("ok"));

        var (status, body) = await AnthropicWire.CreateAsync(
            Target,
            Target.Key,
            Asked(new { role = "user", content = "Answer with the single word: ok" })
        );

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("message", body.GetProperty("type").GetString());
        Assert.Equal("assistant", body.GetProperty("role").GetString());
        Assert.Equal("end_turn", body.GetProperty("stop_reason").GetString());
        Assert.Contains(body.GetProperty("content").EnumerateArray(), block => block.GetProperty("type").GetString() == "text");
        var usage = body.GetProperty("usage");
        Assert.True(usage.GetProperty("input_tokens").GetInt32() > 0);
        Assert.True(usage.GetProperty("output_tokens").GetInt32() > 0);
        Assert.Equal(JsonValueKind.Number, usage.GetProperty("cache_creation_input_tokens").ValueKind);
        Assert.Equal(JsonValueKind.Number, usage.GetProperty("cache_read_input_tokens").ValueKind);
    }

    [Fact]
    public async Task A_tool_use_comes_back_with_its_thinking_and_the_whole_reply_passed_back_with_the_result_is_accepted()
    {
        Target.Prepare(ModelTurn.CallsTool("find_ticker", "{\"ticker\":\"HLVD\"}"));
        var user = new
        {
            role = "user",
            content = "Call the find_ticker tool for Halvard Instruments, ticker HLVD, before you answer anything.",
        };

        var (_, call) = await AnthropicWire.CreateAsync(Target, Target.Key, Asked(user));
        var content = call.GetProperty("content");
        var use = content.EnumerateArray().First(block => block.GetProperty("type").GetString() == "tool_use");
        Target.Prepare(ModelTurn.Says("HLVD it is."));
        var (status, _) = await AnthropicWire.CreateAsync(
            Target,
            Target.Key,
            Asked(
                user,
                new { role = "assistant", content },
                new
                {
                    role = "user",
                    content = new[]
                    {
                        new
                        {
                            type = "tool_result",
                            tool_use_id = use.GetProperty("id").GetString(),
                            content = "HLVD",
                        },
                    },
                }
            )
        );

        Assert.Equal("tool_use", call.GetProperty("stop_reason").GetString());
        Assert.Equal("thinking", content[0].GetProperty("type").GetString());
        Assert.Equal(JsonValueKind.Object, use.GetProperty("input").ValueKind);
        Assert.Equal(HttpStatusCode.OK, status);
    }

    [Fact]
    public async Task A_wrong_key_is_401_with_an_authentication_error()
    {
        var (status, body) = await AnthropicWire.CreateAsync(
            Target,
            "sk-ant-conformance-wrong-key",
            Asked(new { role = "user", content = "hi" })
        );

        Assert.Equal(HttpStatusCode.Unauthorized, status);
        Assert.Equal("authentication_error", body.GetProperty("error").GetProperty("type").GetString());
    }

    [Fact]
    public async Task Forcing_a_tool_while_the_model_thinks_is_400()
    {
        var (status, body) = await AnthropicWire.CreateAsync(
            Target,
            Target.Key,
            new
            {
                model = Target.Model,
                max_tokens = ReplyTokens,
                tools = new[] { AnthropicWire.Tool("find_ticker") },
                tool_choice = new { type = "tool", name = "find_ticker" },
                messages = new[] { new { role = "user", content = "hi" } },
            }
        );

        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Equal("invalid_request_error", body.GetProperty("error").GetProperty("type").GetString());
    }

    [Fact]
    public async Task A_tool_whose_input_may_be_null_is_400()
    {
        var (status, body) = await AnthropicWire.CreateAsync(
            Target,
            Target.Key,
            new
            {
                model = Target.Model,
                max_tokens = ReplyTokens,
                tools = new[]
                {
                    new
                    {
                        name = "find_ticker",
                        description = "Finds the ticker of a company by its name",
                        input_schema = new { type = NullableObject, properties = new { } },
                    },
                },
                messages = new[] { new { role = "user", content = "hi" } },
            }
        );

        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Equal("invalid_request_error", body.GetProperty("error").GetProperty("type").GetString());
    }

    [Fact]
    public async Task A_reply_passed_back_with_fewer_tools_than_it_was_made_with_is_400()
    {
        Target.Prepare(ModelTurn.CallsTool("find_ticker", "{\"ticker\":\"HLVD\"}"));
        var user = new
        {
            role = "user",
            content = "Call the find_ticker tool for Halvard Instruments, ticker HLVD, before you answer anything.",
        };
        object[] both = [AnthropicWire.Tool("find_ticker"), AnthropicWire.Tool("find_name")];
        var (_, call) = await AnthropicWire.CreateAsync(Target, Target.Key, WithTools(both, user));
        var content = call.GetProperty("content");
        var use = content.EnumerateArray().First(block => block.GetProperty("type").GetString() == "tool_use");

        var (status, body) = await AnthropicWire.CreateAsync(
            Target,
            Target.Key,
            WithTools(
                [AnthropicWire.Tool("find_ticker")],
                user,
                new { role = "assistant", content },
                new
                {
                    role = "user",
                    content = new[]
                    {
                        new
                        {
                            type = "tool_result",
                            tool_use_id = use.GetProperty("id").GetString(),
                            content = "HLVD",
                        },
                    },
                }
            )
        );

        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Equal("invalid_request_error", body.GetProperty("error").GetProperty("type").GetString());
    }

    [Fact]
    public async Task A_web_tool_withdrawn_and_the_effort_lowered_in_the_conversation_is_accepted_with_their_betas()
    {
        Target.Prepare(ModelTurn.Says("ok"));

        var (status, _) = await AnthropicWire.CreateAsync(Target, Target.Key, Withdrawing(), [ToolChanges, EffortChanges]);

        Assert.Equal(HttpStatusCode.OK, status);
    }

    [Fact]
    public async Task A_web_tool_withdrawn_in_the_conversation_without_the_betas_is_400()
    {
        var (status, body) = await AnthropicWire.CreateAsync(Target, Target.Key, Withdrawing());

        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Equal("invalid_request_error", body.GetProperty("error").GetProperty("type").GetString());
    }

    private object Withdrawing() =>
        new
        {
            model = Target.Model,
            max_tokens = ReplyTokens,
            output_config = new { effort = "medium" },
            tools = new object[]
            {
                AnthropicWire.Tool("find_ticker"),
                new { type = "web_search_20260209", name = "web_search" },
                new { type = "web_fetch_20260209", name = "web_fetch" },
            },
            messages = new object[]
            {
                new { role = "user", content = "Answer with the single word: ok" },
                new
                {
                    role = "system",
                    content = new[]
                    {
                        new { type = "tool_removal", tool = new { type = "tool_reference", name = "web_search" } },
                        new { type = "tool_removal", tool = new { type = "tool_reference", name = "web_fetch" } },
                    },
                },
                new
                {
                    role = "system",
                    content = Array.Empty<object>(),
                    output_config = new { effort = "low" },
                },
            },
        };

    private object WithTools(object[] tools, params object[] messages) =>
        new
        {
            model = Target.Model,
            max_tokens = ReplyTokens,
            output_config = new { effort = "low" },
            tools,
            messages,
        };
}
