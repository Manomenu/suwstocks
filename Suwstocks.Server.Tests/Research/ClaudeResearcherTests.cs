using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Companies;
using Suwstocks.Ontology.Knowledge;
using Suwstocks.Twins.OpenRouter;

namespace Suwstocks.Server.Tests.Research;

[Collection(typeof(ResearchRunsAlone))]
public sealed class ClaudeResearcherTests(TestDatabase database, ClassServer server) : IClassFixture<ClassServer>
{
    private const string Ashford = "ASHF";

    private TestApp App => server.App;

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static string Arguments(object value) => JsonSerializer.Serialize(value, JsonSerializerOptions.Web);

    private static ScriptedCall Finish() =>
        new("finish", Arguments(new { summary = "Nic nie zapisano.", notFound = RequiredFacts.All.Select(KebabCase.Of) }));

    private WebApplicationFactory<Program> Claude(Dictionary<string, string?>? settings = null) =>
        App.WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration(
                (_, configuration) =>
                    configuration.AddInMemoryCollection(
                        new Dictionary<string, string?>
                        {
                            ["Research:Model"] = "Claude",
                            ["Research:Budgets:Claude:Light:First"] = "0.5",
                            ["Research:Budgets:Claude:Light:Daily"] = "0.1",
                            ["Research:Budgets:Claude:Recommended:First"] = "1.5",
                            ["Research:Budgets:Claude:Recommended:Daily"] = "0.3",
                            ["Research:Budgets:Claude:Recommended:Thinking"] = "High",
                            ["Research:Budgets:Claude:Extended:First"] = "4",
                            ["Research:Budgets:Claude:Extended:Daily"] = "1",
                        }
                            .Concat(settings ?? [])
                            .GroupBy(setting => setting.Key)
                            .ToDictionary(group => group.Key, group => group.Last().Value)
                    )
            )
        );

    private async Task<ResearchRun> ResearchedAsync(WebApplicationFactory<Program> app, params ModelTurn[] script)
    {
        database.SkipWhenUnavailable();
        using var client = app.CreateClient();
        var runs = await client.GetFromJsonAsync<ResearchRun[]>("/api/research/", Cancellation) ?? [];
        if (runs.Any(run => run.Ticker == Ashford))
        {
            await Calls.ResearchEndedAsync(client, Ashford);
        }
        App.Twin.Anthropic.Script(script);
        if ((await client.GetAsync($"/api/companies/{Ashford}", Cancellation)).StatusCode == HttpStatusCode.NotFound)
        {
            Assert.True((await Calls.AddAsync(client, Ashford)).IsSuccessStatusCode);
            return await Calls.ResearchEndedAsync(client, Ashford);
        }
        Assert.NotEqual(true, (await Calls.OwnerAsksClaudeAsync(app, ActionName.ResearchCompany, new { ticker = Ashford })).IsError);
        return await Calls.ResearchEndedAsync(client, Ashford);
    }

    [Fact]
    public async Task Opus_researches_with_the_web_tools_of_its_provider_the_thinking_of_the_profile_and_its_thinking_passed_back()
    {
        await using var claude = Claude();
        var before = App.Twin.Anthropic.Received.Count;

        var run = await ResearchedAsync(
            claude,
            ModelTurn.CallsTool("list_filings", "{}") with
            {
                Searches = 1,
            },
            ModelTurn.CallsTools(Finish())
        );

        Assert.Equal(ResearchFailure.NothingRecorded, run.Failure());
        var requests = App.Twin.Anthropic.Received.Skip(before).ToList();
        Assert.Equal(2, requests.Count);
        var tools = requests[0]
            .GetProperty("tools")
            .EnumerateArray()
            .Select(tool => tool.TryGetProperty("type", out var type) ? type.GetString() : tool.GetProperty("name").GetString())
            .ToList();
        Assert.Contains("web_search_20260209", tools);
        Assert.Contains("web_fetch_20260209", tools);
        Assert.Contains("finish", tools);
        Assert.Equal("high", requests[0].GetProperty("output_config").GetProperty("effort").GetString());
        Assert.Equal("ephemeral", requests[0].GetProperty("cache_control").GetProperty("type").GetString());
        var answered = requests[1]
            .GetProperty("messages")
            .EnumerateArray()
            .First(message => message.GetProperty("role").GetString() == "assistant");
        var blocks = answered.GetProperty("content").EnumerateArray().Select(block => block.GetProperty("type").GetString()).ToList();
        Assert.Equal(["thinking", "server_tool_use", "web_search_tool_result", "tool_use"], blocks);
        Assert.Equal(1, run.Searches);
    }

    [Fact]
    public async Task At_the_budget_Opus_keeps_its_tools_but_loses_the_web_and_thinks_less_for_its_last_two_steps()
    {
        await using var claude = Claude(new() { ["Research:Budgets:Claude:Recommended:First"] = "0.000001" });
        var before = App.Twin.Anthropic.Received.Count;

        var run = await ResearchedAsync(
            claude,
            ModelTurn.CallsTool("list_filings", "{}"),
            ModelTurn.CallsTool("list_filings", "{}") with
            {
                Searches = 1,
            },
            ModelTurn.CallsTools(Finish())
        );

        var requests = App.Twin.Anthropic.Received.Skip(before).ToList();
        Assert.Equal(3, requests.Count);
        Assert.Equal(ResearchFailure.NothingRecorded, run.Failure());
        Assert.Equal(0, run.Searches);
        Assert.All(requests, request => Assert.Equal(Offered(requests[0]), Offered(request)));
        Assert.All(requests, request => Assert.False(request.TryGetProperty("tool_choice", out _)));
        Assert.Equal(
            [
                [],
                ["web_search", "web_fetch", "low"],
                ["web_search", "web_fetch", "low"],
            ],
            requests.Select(Closing).ToArray()
        );
    }

    private static string[] Closing(JsonElement request) =>
        [
            .. request
                .GetProperty("messages")
                .EnumerateArray()
                .Where(message => message.GetProperty("role").GetString() == "system")
                .SelectMany(message =>
                    message.TryGetProperty("output_config", out var output)
                        ? [output.GetProperty("effort").GetString() ?? ""]
                        : message
                            .GetProperty("content")
                            .EnumerateArray()
                            .Select(block => block.GetProperty("tool").GetProperty("name").GetString() ?? "")
                ),
        ];

    [Fact]
    public async Task When_a_paused_reply_fails_to_continue_the_parts_already_answered_are_priced_and_counted()
    {
        await using var claude = Claude();
        using var client = claude.CreateClient();

        var run = await ResearchedAsync(
            claude,
            ModelTurn.Pauses() with
            {
                PromptTokens = 10_000,
                OutputTokens = 1_000,
                Searches = 1,
            },
            ModelTurn.Fails(529, "Overloaded")
        );

        var sql = $"select cost_usd, searches from work_log where company = '{Ashford}' and step = 'model-call' order by id desc limit 1";
        var lines = await client.GetFromJsonAsync<JsonElement[]>($"/api/work-log?sql={Uri.EscapeDataString(sql)}", Cancellation) ?? [];
        Assert.Equal(ResearchFailure.ModelUnavailable, run.Failure());
        Assert.Equal(1, run.Searches);
        Assert.Equal(0.07m, lines.Single().GetProperty("cost_usd").GetDecimal());
        Assert.Equal(1, lines.Single().GetProperty("searches").GetInt32());
    }

    private static string?[] Offered(JsonElement request) =>
        [.. request.GetProperty("tools").EnumerateArray().Select(tool => tool.GetProperty("name").GetString())];

    [Theory]
    [Trait("criterion", "AC-service-twin-2")]
    [InlineData(402, "Your organization is out of credits", ResearchFailure.ModelOutOfCredits)]
    [InlineData(400, "Your credit balance is too low to access the Anthropic API.", ResearchFailure.ModelOutOfCredits)]
    [InlineData(429, "Number of request tokens has exceeded your rate limit", ResearchFailure.ModelRateLimited)]
    [InlineData(529, "Overloaded", ResearchFailure.ModelUnavailable)]
    [InlineData(400, "messages: text content blocks must be non-empty", ResearchFailure.ModelRejected)]
    public async Task A_refusal_of_the_Claude_API_ends_the_research_with_its_named_reason(
        int status,
        string message,
        ResearchFailure expected
    )
    {
        await using var claude = Claude();

        var run = await ResearchedAsync(claude, ModelTurn.Fails(status, message));

        Assert.Equal(expected, run.Failure());
    }

    [Fact]
    [Trait("criterion", "AC-service-twin-2")]
    public async Task Without_a_key_the_research_ends_as_not_configured_and_nothing_is_sent()
    {
        await using var claude = Claude(new() { ["Anthropic:ApiKey"] = "" });
        var before = App.Twin.Anthropic.Received.Count;

        var run = await ResearchedAsync(claude);

        Assert.Equal(ResearchFailure.ModelNotConfigured, run.Failure());
        Assert.Equal(before, App.Twin.Anthropic.Received.Count);
    }

    [Fact]
    public async Task Without_any_price_the_research_does_not_start_and_says_why()
    {
        await using var claude = Claude(new() { [$"Anthropic:Models:{TestApp.ClaudeModel}:PricedAs"] = "anthropic/not-listed" });
        var before = App.Twin.Anthropic.Received.Count;

        var run = await ResearchedAsync(claude);

        Assert.Equal(ResearchFailure.ModelPriceUnknown, run.Failure());
        Assert.Equal(before, App.Twin.Anthropic.Received.Count);
    }

    [Fact]
    public async Task The_budget_options_name_the_model_and_the_thinking_of_each_profile()
    {
        await using var claude = Claude();
        using var client = claude.CreateClient();

        var options = await client.GetFromJsonAsync<BudgetOption[]>("/api/research/budgets", JsonSerializerOptions.Web, Cancellation) ?? [];

        Assert.All(options, option => Assert.Equal("Opus 5.5", option.Model));
        Assert.Equal([ModelThinking.Medium, ModelThinking.High, ModelThinking.High], options.Select(option => option.Thinking).ToArray());
    }
}
