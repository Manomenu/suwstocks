using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Basics;
using Suwstocks.Ontology.Companies;
using Suwstocks.Server.Api;
using Suwstocks.Server.Mcp;

namespace Suwstocks.Server.Tests;

internal static class Calls
{
    public static string FreshTicker() => new(RandomNumberGenerator.GetItems<char>("ABCDEFGHIJKLMNOPQRSTUVWXYZ", 5));

    public static async Task<HttpResponseMessage> RunAsync(HttpClient client, string action, object input, string? actor = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/actions/{action}") { Content = JsonContent.Create(input) };
        if (actor is not null)
        {
            request.Headers.Add(ActionEndpoints.ActorHeader, actor);
        }
        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    public static async Task<HttpResponseMessage> AddAsync(HttpClient client, string ticker, string? actor = null)
    {
        var added = await RunAsync(client, "add-company", new { ticker }, actor);
        if (added.IsSuccessStatusCode)
        {
            (await RunAsync(client, "research-company", new { ticker })).EnsureSuccessStatusCode();
            await ResearchEndedAsync(client, ticker);
        }
        return added;
    }

    public static async Task CheckBasicsAsync(IServiceProvider services, string ticker)
    {
        var action = services.GetRequiredService<ActionRegistry>().Actions.OfType<RecordBasics>().Single();
        var answers = Enum.GetValues<BasicsRule>().Select(rule => BasicsAnswerInput.Missing(rule, BasicsGap.FilingsUnavailable)).ToList();
        var outcome = await services
            .GetRequiredService<ActionPipeline>()
            .RunAsync(action, Actor.BasicsCheck, new RecordBasicsInput(ticker, null, answers), TestContext.Current.CancellationToken);
        Assert.Null(outcome.Match<ActionRefusal?>(_ => null, reason => reason));
    }

    public static async Task<ResearchRun> ResearchEndedAsync(HttpClient client, string ticker)
    {
        for (var attempt = 0; attempt < 200; attempt++)
        {
            var runs = await client.GetFromJsonAsync<ResearchRun[]>("/api/research/", TestContext.Current.CancellationToken) ?? [];
            if (runs.SingleOrDefault(run => run.Ticker == ticker) is { State: not ResearchRunning } run)
            {
                return run;
            }
            await Task.Delay(TimeSpan.FromMilliseconds(50), TestContext.Current.CancellationToken);
        }
        throw new TimeoutException($"The research of {ticker} did not end within 10 seconds.");
    }

    public static object Assumption(string claim = "Cloud grows faster than hardware") =>
        new
        {
            kind = "must-happen",
            claim,
            watch = new { indicator = "revenue-engine-growth", subject = new { name = "Chmura" } },
            threshold = "two quarters in a row slower",
            horizon = "2027",
        };

    public static object Added(object? draft = null) => new { change = "add", draft = draft ?? Assumption() };

    public static async Task FollowAsync(HttpClient client, string ticker)
    {
        await AddAsync(client, ticker);
        var thesis = await RunAsync(
            client,
            "change-thesis",
            new
            {
                company = ticker,
                sentence = "Axon turns police work into revenue lines",
                assumptions = new[] { Added() },
            }
        );
        Assert.True(thesis.IsSuccessStatusCode, await thesis.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        await ResearchEndedAsync(client, ticker);
    }

    public static async Task<string?> RefusalOf(HttpResponseMessage response)
    {
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        return problem.TryGetProperty("code", out var code) ? code.GetString() : null;
    }

    public static async Task<JournalEntry[]> HistoryAsync(HttpClient client, string ticker) =>
        await client.GetFromJsonAsync<JournalEntry[]>($"/api/companies/{ticker}/history", TestContext.Current.CancellationToken) ?? [];

    public static async Task<JournalEntry[]> HistoryWithoutResearchAsync(HttpClient client, string ticker) =>
        [
            .. (await HistoryAsync(client, ticker)).Where(entry =>
                entry.Action is not (ActionName.ResearchCompany or ActionName.FinishResearch)
            ),
        ];

    public static Task<Company?> CompanyAsync(HttpClient client, string ticker) =>
        client.GetFromJsonAsync<Company?>($"/api/companies/{ticker}", TestContext.Current.CancellationToken);

    public static async Task<CallToolResult> OwnerAsksClaudeAsync(WebApplicationFactory<Program> app, ActionName action, object input)
    {
        await using var transport = ClaudeTransport(app);
        await using var claude = await McpClient.CreateAsync(transport, cancellationToken: TestContext.Current.CancellationToken);
        return await claude.CallToolAsync(
            KebabCase.Of(action),
            new Dictionary<string, object?> { ["ownerAsked"] = true, ["input"] = input },
            cancellationToken: TestContext.Current.CancellationToken
        );
    }

    public static HttpClientTransport ClaudeTransport(WebApplicationFactory<Program> app) =>
        new(
            new HttpClientTransportOptions
            {
                Endpoint = new Uri(app.Server.BaseAddress, McpDoor.Route),
                TransportMode = HttpTransportMode.StreamableHttp,
            },
            app.CreateDefaultClient(new CancelledRequestThrows()),
            ownsHttpClient: true
        );

    public static string TextOf(CallToolResult result) =>
        string.Concat(result.Content.OfType<TextContentBlock>().Select(block => block.Text));
}
