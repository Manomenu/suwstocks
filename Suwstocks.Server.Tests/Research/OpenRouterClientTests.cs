using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Suwstocks.Ontology.Companies;
using Suwstocks.Server.Research;
using Suwstocks.Twins.Api;
using Suwstocks.Twins.OpenRouter;

namespace Suwstocks.Server.Tests.Research;

public sealed class OpenRouterClientTests(TestDatabase database, ClassServer server) : IClassFixture<ClassServer>
{
    private static readonly ChatTool ReadFiling = ChatTool.Of(
        "read_filing",
        "Reads a filing of the company",
        JsonDocument.Parse("""{"type":"object","properties":{"form":{"type":"string"}},"required":["form"]}""").RootElement
    );

    private TestApp App => server.App;

    private static Task<ServiceReply<ModelReply, ModelRefusal>> AskAsync(
        WebApplicationFactory<Program> app,
        IReadOnlyList<ChatMessage> messages,
        params ChatTool[] tools
    ) =>
        app
            .Services.GetRequiredService<OpenRouterClient>()
            .CompleteAsync(messages, tools, null, null, ModelThinking.Default, TestContext.Current.CancellationToken);

    private static ModelReply Answered(ServiceReply<ModelReply, ModelRefusal> reply) =>
        reply.Match(answer => answer, failure => throw new InvalidOperationException($"expected an answer, got {failure}"));

    private static ModelFailure? FailureOf(ServiceReply<ModelReply, ModelRefusal> reply) =>
        reply.Match(_ => (ModelFailure?)null, refusal => refusal.Failure);

    private static WebApplicationFactory<Program> With(TestApp app, Dictionary<string, string?> settings) =>
        app.WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(settings))
        );

    [Fact]
    [Trait("criterion", "AC-service-twin-1")]
    public async Task The_answer_of_the_model_comes_back_typed_and_the_request_carried_the_configured_model_the_prompt_and_the_tools()
    {
        database.SkipWhenUnavailable();
        App.Twin.OpenRouter.Script(ModelTurn.Says("Halvard makes test instruments."));

        var reply = Answered(
            await AskAsync(App, [ChatMessage.System("You research one company."), ChatMessage.User("What does HLVD make?")], ReadFiling)
        );
        var received = App.Twin.OpenRouter.Received[^1];

        Assert.Equal("Halvard makes test instruments.", reply.Message.Content);
        Assert.Equal(FinishReason.Stop, reply.FinishReason);
        Assert.True(reply.Usage.TotalTokens > 0);
        Assert.Equal(TestApp.Model, received.Model);
        Assert.Equal("You research one company.", received.SystemPrompt);
        Assert.Equal(["read_filing"], received.ToolNames);
    }

    [Fact]
    [Trait("criterion", "AC-service-twin-1")]
    public async Task Tool_calls_scripted_across_turns_come_back_in_order_and_the_answers_to_them_are_accepted()
    {
        database.SkipWhenUnavailable();
        App.Twin.OpenRouter.Script(
            ModelTurn.CallsTools(
                new ScriptedCall("read_filing", """{"form":"10-K"}"""),
                new ScriptedCall("read_filing", """{"form":"10-Q"}""")
            ),
            ModelTurn.Says("Revenue grew 11%.")
        );
        List<ChatMessage> conversation = [ChatMessage.System("You research one company."), ChatMessage.User("Research HLVD.")];

        var first = Answered(await AskAsync(App, conversation, ReadFiling));
        conversation.Add(first.Message);
        conversation.AddRange(
            (first.Message.ToolCalls ?? []).Select(call => ChatMessage.ToolResult(call, $"the {call.Function.Arguments} filing"))
        );
        var second = Answered(await AskAsync(App, conversation, ReadFiling));

        Assert.Equal(FinishReason.ToolCalls, first.FinishReason);
        Assert.Equal(
            ["""{"form":"10-K"}""", """{"form":"10-Q"}"""],
            (first.Message.ToolCalls ?? []).Select(call => call.Function.Arguments)
        );
        Assert.All(first.Message.ToolCalls ?? [], call => Assert.Equal("read_filing", call.Function.Name));
        Assert.Equal(FinishReason.Stop, second.FinishReason);
        Assert.Equal("Revenue grew 11%.", second.Message.Content);
    }

    [Fact]
    [Trait("criterion", "AC-service-twin-1")]
    public async Task Malformed_tool_arguments_reach_the_caller_as_written_and_a_refusal_comes_back_as_a_content_filter_with_its_text()
    {
        database.SkipWhenUnavailable();
        App.Twin.OpenRouter.Script(ModelTurn.CallsTool("read_filing", "{\"form\": 10-K"), ModelTurn.Refuses("I cannot help with that."));

        var malformed = Answered(await AskAsync(App, [ChatMessage.User("Research HLVD.")], ReadFiling));
        var refused = Answered(await AskAsync(App, [ChatMessage.User("Research HLVD.")], ReadFiling));

        Assert.Equal("{\"form\": 10-K", Assert.Single(malformed.Message.ToolCalls ?? []).Function.Arguments);
        Assert.Equal(FinishReason.ContentFilter, refused.FinishReason);
        Assert.Equal("I cannot help with that.", refused.Message.Refusal);
        Assert.Null(refused.Message.Content);
    }

    [Theory]
    [InlineData(400, nameof(ModelFailure.Rejected))]
    [InlineData(402, nameof(ModelFailure.OutOfCredits))]
    [InlineData(403, nameof(ModelFailure.Rejected))]
    [InlineData(408, nameof(ModelFailure.Unavailable))]
    [InlineData(429, nameof(ModelFailure.RateLimited))]
    [InlineData(502, nameof(ModelFailure.Unavailable))]
    [InlineData(503, nameof(ModelFailure.Unavailable))]
    [Trait("criterion", "AC-service-twin-2")]
    public async Task An_error_status_of_OpenRouter_is_a_failure_from_the_closed_set(int status, string expected)
    {
        database.SkipWhenUnavailable();
        App.Twin.OpenRouter.Script(ModelTurn.Fails(status, "scripted failure"));

        var reply = await AskAsync(App, [ChatMessage.User("Research HLVD.")]);

        Assert.Equal(expected, FailureOf(reply).ToString());
    }

    [Fact]
    [Trait("criterion", "AC-service-twin-2")]
    public async Task A_model_failing_during_generation_is_unavailable_although_the_status_is_200()
    {
        database.SkipWhenUnavailable();
        App.Twin.OpenRouter.Script(ModelTurn.FailsDuringGeneration("Provider returned error"));

        Assert.Equal(ModelFailure.Unavailable, FailureOf(await AskAsync(App, [ChatMessage.User("Research HLVD.")])));
    }

    [Fact]
    [Trait("criterion", "AC-service-twin-2")]
    public async Task Without_a_key_nothing_is_sent_and_a_refused_key_or_an_unknown_model_is_a_failure_from_the_closed_set()
    {
        database.SkipWhenUnavailable();
        await using var withoutKey = With(App, new() { ["OpenRouter:ApiKey"] = "" });
        await using var wrongKey = With(App, new() { ["OpenRouter:ApiKey"] = "not-the-key" });
        await using var unknownModel = With(
            App,
            new() { ["OpenRouter:Model"] = "nosuch/model", ["OpenRouter:Names:nosuch/model"] = "No Such Model" }
        );
        var before = App.Twin.OpenRouter.Received.Count;

        var noKey = await AskAsync(withoutKey, [ChatMessage.User("Research HLVD.")]);
        var sentWithoutKey = App.Twin.OpenRouter.Received.Count - before;

        Assert.Equal(ModelFailure.NotConfigured, FailureOf(noKey));
        Assert.Equal(0, sentWithoutKey);
        Assert.Equal(ModelFailure.NotConfigured, FailureOf(await AskAsync(wrongKey, [ChatMessage.User("Research HLVD.")])));
        Assert.Equal(ModelFailure.Rejected, FailureOf(await AskAsync(unknownModel, [ChatMessage.User("Research HLVD.")])));
    }

    [Fact]
    [Trait("criterion", "AC-service-twin-3")]
    public async Task The_same_app_pointed_at_another_address_talks_to_that_address()
    {
        database.SkipWhenUnavailable();
        await using var other = RunningTwin.Start(new OpenRouterState(TestApp.OpenRouterKey, [TestApp.Model]));
        other.OpenRouter.Script(ModelTurn.Says("from the other twin"));
        await using var repointed = With(App, TestApp.PointedAt(other));
        var before = App.Twin.OpenRouter.Received.Count;

        var reply = Answered(await AskAsync(repointed, [ChatMessage.User("Research HLVD.")]));

        Assert.Equal("from the other twin", reply.Message.Content);
        Assert.Single(other.OpenRouter.Received);
        Assert.Equal(before, App.Twin.OpenRouter.Received.Count);
    }
}
