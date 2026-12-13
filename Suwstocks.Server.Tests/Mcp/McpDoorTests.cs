using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Knowledge;
using Suwstocks.Server.Api;
using Suwstocks.Server.Mcp;
using Suwstocks.Server.Tests.Knowledge;

namespace Suwstocks.Server.Tests.Mcp;

public sealed class McpDoorTests(TestDatabase database, ClassServer server) : IClassFixture<ClassServer>
{
    private const string OwnerAsked = "ownerAsked";

    private const string AsOf = "asOf";

    private const string Text = "text";
    private const string Sql = "sql";
    private const string Quarter = "2026Q3";

    private TestApp App => server.App;

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Every_registered_action_and_every_read_is_a_tool_and_nothing_else_is()
    {
        await using var transport = Transport();
        await using var claude = await McpClient.CreateAsync(transport, cancellationToken: Cancellation);
        var actions = App.Services.GetRequiredService<ActionRegistry>().Actions;

        var tools = (await claude.ListToolsAsync(cancellationToken: Cancellation)).ToDictionary(tool => tool.Name);

        Assert.Equivalent(
            actions.Select(action => KebabCase.Of(action.Name)).Concat(ServerApp.Reads.Select(read => read.Name)),
            tools.Keys,
            strict: true
        );
        foreach (var action in actions)
        {
            var tool = tools[KebabCase.Of(action.Name)].ProtocolTool;
            Assert.Equal(action.Description, tool.Description);
            Assert.Equal(!action.Actors.Contains(Actor.Claude), RequiredArguments(tool).Contains(OwnerAsked));
        }
    }

    [Fact]
    public void Every_get_route_under_api_is_a_read_tool_and_every_read_tool_is_a_get_route()
    {
        string[] notReadsOfTheOntology =
        [
            "/api/health",
            "/api/actions/",
            CompanyLogoEndpoints.Route,
            DebugEndpoints.Route,
            ClockEndpoints.Route,
        ];
        var getRoutes = App
            .Services.GetRequiredService<EndpointDataSource>()
            .Endpoints.OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods.Contains("GET") == true)
            .Select(endpoint => "/" + endpoint.RoutePattern.RawText?.TrimStart('/'))
            .Where(route => route.StartsWith("/api/", StringComparison.Ordinal))
            .Except(notReadsOfTheOntology);

        Assert.Equivalent(getRoutes, ServerApp.Reads.Select(read => read.Route), strict: true);
    }

    [Fact]
    public async Task A_claude_action_runs_without_the_owners_word_and_the_journal_says_claude_ran_it()
    {
        database.SkipWhenUnavailable();
        await using var transport = Transport();
        await using var claude = await McpClient.CreateAsync(transport, cancellationToken: Cancellation);
        using var client = App.CreateClient();
        var ticker = Calls.FreshTicker();
        await Calls.AddAsync(client, ticker);

        var result = await claude.CallToolAsync(
            KebabCase.Of(ActionName.RecordObservation),
            new Dictionary<string, object?> { ["input"] = Facts.Share(ticker, 34.5m, Facts.Filing()) },
            cancellationToken: Cancellation
        );

        Assert.NotEqual(true, result.IsError);
        var entry = (await Calls.HistoryAsync(client, ticker))[0];
        Assert.Equal((Actor.Claude, ActionName.RecordObservation), (entry.Actor, entry.Action));
    }

    [Fact]
    public async Task An_owner_only_action_without_the_owners_word_is_refused_and_changes_nothing()
    {
        database.SkipWhenUnavailable();
        await using var transport = Transport();
        await using var claude = await McpClient.CreateAsync(transport, cancellationToken: Cancellation);
        using var client = App.CreateClient();
        var ticker = Calls.FreshTicker();

        var result = await AddAsync(claude, ticker, ownerAsked: false);

        Assert.True(result.IsError);
        Assert.Contains(KebabCase.Of(ActionRefusal.ActorNotAllowed), TextOf(result), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/companies/{ticker}", Cancellation)).StatusCode);
        Assert.Empty(await Calls.HistoryAsync(client, ticker));
    }

    [Fact]
    public async Task An_owner_only_action_on_the_owners_word_runs_and_the_journal_says_the_owner_ran_it_through_claude()
    {
        database.SkipWhenUnavailable();
        await using var transport = Transport();
        await using var claude = await McpClient.CreateAsync(transport, cancellationToken: Cancellation);
        using var client = App.CreateClient();
        var ticker = Calls.FreshTicker();

        var result = await AddAsync(claude, ticker, ownerAsked: true);

        Assert.NotEqual(true, result.IsError);
        Assert.NotNull(await Calls.CompanyAsync(client, ticker));
        var entry = Assert.Single(await Calls.HistoryAsync(client, ticker), entry => entry.Action == ActionName.AddCompany);
        Assert.Equal(Actor.OwnerViaClaude, entry.Actor);
    }

    [Fact]
    public async Task Every_action_claude_may_not_run_is_refused_without_the_owners_word()
    {
        await using var transport = Transport();
        await using var claude = await McpClient.CreateAsync(transport, cancellationToken: Cancellation);
        var ownerOnly = App.Services.GetRequiredService<ActionRegistry>().Actions.Where(action => !action.Actors.Contains(Actor.Claude));

        foreach (var action in ownerOnly)
        {
            var result = await claude.CallToolAsync(
                KebabCase.Of(action.Name),
                new Dictionary<string, object?> { [OwnerAsked] = false, ["input"] = new { } },
                cancellationToken: Cancellation
            );

            Assert.True(result.IsError, KebabCase.Of(action.Name));
            Assert.Contains(KebabCase.Of(ActionRefusal.ActorNotAllowed), TextOf(result), StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task Every_read_tool_returns_what_its_get_route_returns_with_and_without_as_of()
    {
        database.SkipWhenUnavailable();
        await using var transport = Transport();
        await using var claude = await McpClient.CreateAsync(transport, cancellationToken: Cancellation);
        using var client = App.CreateClient();
        var ticker = Calls.FreshTicker();
        await Calls.AddAsync(client, ticker);
        await Calls.CheckBasicsAsync(App.Services, ticker);
        var observed = await Facts.EntryOf(await Facts.ObserveAsync(client, Facts.Share(ticker, 34.5m, Facts.Filing())));
        var happened = await Calls.RunAsync(
            client,
            "record-event",
            new
            {
                company = ticker,
                kind = "legal",
                title = $"Pozew {ticker}",
                occurredOn = "2025-10-01",
                source = Facts.Filing(),
            },
            "agent"
        );
        Assert.True(happened.IsSuccessStatusCode);
        var asOfWithoutOffset = observed
            .At.UtcDateTime.AddMinutes(30)
            .ToString("yyyy-MM-ddTHH:mm:ss.fffffff", CultureInfo.InvariantCulture);
        var tools = (await claude.ListToolsAsync(cancellationToken: Cancellation)).ToDictionary(tool => tool.Name);

        foreach (var read in ServerApp.Reads)
        {
            var path = read.Route.Replace("{ticker}", ticker, StringComparison.Ordinal);
            var arguments = read.Route.Contains("{ticker}", StringComparison.Ordinal) ? Ticker(ticker) : [];
            if (read.Route.Contains("{quarter}", StringComparison.Ordinal))
            {
                path = path.Replace("{quarter}", Quarter, StringComparison.Ordinal);
                arguments["quarter"] = Quarter;
            }
            if (RequiredArguments(tools[read.Name].ProtocolTool).Contains(Text))
            {
                arguments[Text] = ticker;
                path = $"{path}?{Text}={ticker}";
            }
            if (RequiredArguments(tools[read.Name].ProtocolTool).Contains(Sql))
            {
                arguments[Sql] = "select 1 as one";
                path = $"{path}?{Sql}={Uri.EscapeDataString("select 1 as one")}";
            }
            Assert.True(
                JsonNode.DeepEquals(
                    Mine(await GetAsync(client, path), ticker),
                    Mine(await ReadAsync(claude, read.Name, arguments), ticker)
                ),
                read.Name
            );
            if (!tools[read.Name].ProtocolTool.InputSchema.GetProperty("properties").TryGetProperty(AsOf, out _))
            {
                continue;
            }
            var byGet = await GetAsync(client, $"{path}?{AsOf}={Uri.EscapeDataString(asOfWithoutOffset)}");
            Assert.NotEqual("[]", byGet?.ToJsonString());
            Assert.True(
                JsonNode.DeepEquals(byGet, await ReadAsync(claude, read.Name, new(arguments) { [AsOf] = asOfWithoutOffset })),
                $"{read.Name} with an asOf without an offset"
            );
        }
        var knownByGet = await client.GetFromJsonAsync<CompanyKnowledge>(
            $"/api/companies/{ticker}/knowledge?{AsOf}={Uri.EscapeDataString(asOfWithoutOffset)}",
            Cancellation
        );
        Assert.NotEmpty(Facts.ShareSlot(knownByGet ?? throw new InvalidOperationException("No knowledge.")).Observations);
    }

    private HttpClientTransport Transport() =>
        new(
            new HttpClientTransportOptions
            {
                Endpoint = new Uri(App.Server.BaseAddress, McpDoor.Route),
                TransportMode = HttpTransportMode.StreamableHttp,
            },
            App.CreateClient(),
            ownsHttpClient: true
        );

    private static ValueTask<CallToolResult> AddAsync(McpClient claude, string ticker, bool ownerAsked) =>
        claude.CallToolAsync(
            KebabCase.Of(ActionName.AddCompany),
            new Dictionary<string, object?> { [OwnerAsked] = ownerAsked, ["input"] = new { ticker } },
            cancellationToken: Cancellation
        );

    private static Dictionary<string, object?> Ticker(string ticker) => new() { ["ticker"] = ticker };

    private static async Task<JsonNode?> ReadAsync(McpClient claude, string tool, Dictionary<string, object?> arguments)
    {
        var result = await claude.CallToolAsync(tool, arguments, cancellationToken: Cancellation);
        Assert.NotEqual(true, result.IsError);
        return TextOf(result) is { Length: > 0 } text ? JsonNode.Parse(text) : null;
    }

    private static async Task<JsonNode?> GetAsync(HttpClient client, string path)
    {
        using var response = await client.GetAsync(path, Cancellation);
        return response.StatusCode == HttpStatusCode.NotFound
            ? null
            : await response.EnsureSuccessStatusCode().Content.ReadFromJsonAsync<JsonNode>(Cancellation);
    }

    private static readonly string[] CompanyKeys = ["ticker", "company"];

    private static JsonNode? Mine(JsonNode? read, string ticker) =>
        read is JsonArray items
        && CompanyKeys.FirstOrDefault(key => items.All(item => item is JsonObject one && one.ContainsKey(key))) is { } key
            ? new JsonArray([.. items.Where(item => item?[key]?.GetValue<string>() == ticker).Select(item => item?.DeepClone())])
            : read;

    private static string TextOf(CallToolResult result) =>
        string.Concat(result.Content.OfType<TextContentBlock>().Select(block => block.Text));

    private static List<string?> RequiredArguments(Tool tool) =>
        tool.InputSchema.TryGetProperty("required", out var required)
            ? [.. required.EnumerateArray().Select(name => name.GetString())]
            : [];
}
