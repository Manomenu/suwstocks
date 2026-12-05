using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Suwbackkit.Testing;
using Suwstocks.Server.Notes;
using Suwstocks.Twins.Api;
using Suwstocks.Twins.Slack;

namespace Suwstocks.Server.Tests.Sharing;

public sealed class ShareEndpointsTests(TestDatabase database, ClassServer server) : IClassFixture<ClassServer>
{
    private TestApp App => server.App;

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private string NewChannel()
    {
        var id = $"C{Guid.NewGuid():N}"[..11].ToUpperInvariant();
        App.Twin.Slack.AddChannel(id, id.ToLowerInvariant());
        return id;
    }

    private static async Task<Note> CreateNoteAsync(HttpClient client)
    {
        var text = $"note {Guid.NewGuid():N}";
        var created = await client.PostAsJsonAsync("/api/notes", new { text }, Cancellation);
        return await created.Content.ReadFromJsonAsync<Note>(Cancellation) ?? throw new InvalidOperationException("no note created");
    }

    private static Task<HttpResponseMessage> ShareAsync(HttpClient client, Guid id, string? channelId) =>
        client.PostAsJsonAsync($"/api/notes/{id}/share", new { channelId }, Cancellation);

    private static async Task<string> CodeOfAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation)).GetProperty("code").GetString() ?? "";

    private static async Task<List<string>> HistoryOfAsync(RunningTwin twin, string token, string channel)
    {
        using var http = new HttpClient();
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            new Uri(twin.SlackBaseAddress, $"conversations.history?channel={channel}")
        );
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var response = await http.SendAsync(request, Cancellation);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        return [.. body.GetProperty("messages").EnumerateArray().Select(message => message.GetProperty("text").GetString() ?? "")];
    }

    [Fact]
    [Trait("criterion", "AC-service-twin-1")]
    public async Task A_shared_note_answers_with_the_channel_and_the_ts_and_its_text_is_in_the_channel_history()
    {
        database.SkipWhenUnavailable();
        var channel = NewChannel();
        using var client = App.CreateClient();
        var note = await CreateNoteAsync(client);

        var response = await ShareAsync(client, note.Id, channel);
        var shared = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        var history = await HistoryOfAsync(App.Twin, TestApp.SlackToken, channel);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(channel, shared.GetProperty("channelId").GetString());
        Assert.Matches(@"^\d+\.\d{6}$", shared.GetProperty("messageTs").GetString());
        Assert.Equal([note.Text], history);
    }

    [Fact]
    [Trait("criterion", "AC-service-twin-2")]
    public async Task A_channel_that_does_not_exist_is_refused_as_channel_not_found_and_nothing_is_sent()
    {
        database.SkipWhenUnavailable();
        using var client = App.CreateClient();
        var note = await CreateNoteAsync(client);

        var response = await ShareAsync(client, note.Id, "C0NOSUCH000");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("share.channelNotFound", await CodeOfAsync(response));
    }

    [Fact]
    [Trait("criterion", "AC-service-twin-2")]
    public async Task A_note_that_does_not_exist_is_refused_and_Slack_gets_no_request()
    {
        database.SkipWhenUnavailable();
        var channel = NewChannel();
        var before = App.Twin.Slack.RequestCount;
        using var client = App.CreateClient();

        var response = await ShareAsync(client, Guid.NewGuid(), channel);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("share.noteNotFound", await CodeOfAsync(response));
        Assert.Equal(before, App.Twin.Slack.RequestCount);
    }

    [Fact]
    [Trait("criterion", "AC-service-twin-2")]
    public async Task A_token_Slack_rejects_is_refused_as_integration_not_configured_and_the_token_is_never_shown()
    {
        database.SkipWhenUnavailable();
        const string secret = "xoxb-secret-that-slack-rejects";
        using var logs = new CapturedLogs();
        var channel = NewChannel();
        using var app = App.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration(
                (_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["Slack:Token"] = secret })
            );
            builder.ConfigureLogging(logging => logging.AddProvider(logs));
        });
        using var client = app.CreateClient();
        var note = await CreateNoteAsync(client);

        var response = await ShareAsync(client, note.Id, channel);
        var body = await response.Content.ReadAsStringAsync(Cancellation);

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.Contains("share.integrationNotConfigured", body, StringComparison.Ordinal);
        Assert.DoesNotContain(secret, body, StringComparison.Ordinal);
        Assert.Contains(logs.Entries, entry => entry.Message.Contains("invalid_auth", StringComparison.Ordinal));
        Assert.DoesNotContain(logs.Entries, entry => $"{entry.Message}\n{entry.Exception}".Contains(secret, StringComparison.Ordinal));
    }

    [Fact]
    [Trait("criterion", "AC-service-twin-2")]
    public async Task A_channel_that_answers_with_a_server_error_is_refused_as_service_unavailable()
    {
        database.SkipWhenUnavailable();
        var channel = NewChannel();
        App.Twin.Slack.FailChannel(channel);
        using var client = App.CreateClient();
        var note = await CreateNoteAsync(client);

        var response = await ShareAsync(client, note.Id, channel);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("share.serviceUnavailable", await CodeOfAsync(response));
    }

    [Fact]
    [Trait("criterion", "AC-service-twin-2")]
    public async Task A_Slack_that_does_not_answer_at_all_is_refused_as_service_unavailable()
    {
        database.SkipWhenUnavailable();
        var gone = RunningTwin.Start(new SlackState(TestApp.SlackToken));
        var address = gone.SlackBaseAddress.AbsoluteUri;
        await gone.DisposeAsync();
        using var app = App.WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration(
                (_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["Slack:BaseUrl"] = address })
            )
        );
        using var client = app.CreateClient();
        var note = await CreateNoteAsync(client);

        var response = await ShareAsync(client, note.Id, "C0ANY000000");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("share.serviceUnavailable", await CodeOfAsync(response));
    }

    [Fact]
    [Trait("criterion", "AC-service-twin-3")]
    public async Task The_same_app_pointed_at_another_address_talks_to_that_address()
    {
        database.SkipWhenUnavailable();
        await using var other = RunningTwin.Start(new SlackState("other-token").AddChannel("C0OTHER", "other"));
        using var app = App.WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration(
                (_, configuration) =>
                    configuration.AddInMemoryCollection(
                        new Dictionary<string, string?>
                        {
                            ["Slack:BaseUrl"] = other.SlackBaseAddress.AbsoluteUri,
                            ["Slack:Token"] = "other-token",
                        }
                    )
            )
        );
        using var client = app.CreateClient();
        var note = await CreateNoteAsync(client);
        var firstBefore = App.Twin.Slack.RequestCount;

        var response = await ShareAsync(client, note.Id, "C0OTHER");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal([note.Text], await HistoryOfAsync(other, "other-token", "C0OTHER"));
        Assert.Equal(firstBefore, App.Twin.Slack.RequestCount);
    }

    [Fact]
    [Trait("criterion", "AC-service-twin-3")]
    public void The_Slack_address_is_read_from_the_Slack_section_of_the_configuration_only()
    {
        var options = App.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<Suwstocks.Server.Slack.SlackOptions>>().Value;

        Assert.Equal(App.Twin.SlackBaseAddress.AbsoluteUri, options.BaseUrl);
    }
}
