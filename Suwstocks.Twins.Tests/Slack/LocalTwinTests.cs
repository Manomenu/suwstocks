using System.Text.Json;
using Suwstocks.Twins.Api;

namespace Suwstocks.Twins.Tests.Slack;

public sealed class LocalTwinTests
{
    private static JsonElement Settings(string project, string file) =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(RepositoryRoot.Path, project, file))).RootElement;

    [Fact]
    [Trait("criterion", "AC-service-twin-8")]
    public void The_development_configuration_points_Slack_at_the_address_the_twin_listens_on()
    {
        var baseUrl = Settings("Suwstocks.Server", "appsettings.Development.json").GetProperty("Slack").GetProperty("BaseUrl").GetString();
        var listensOn = Settings("Suwstocks.Twins", "appsettings.json").GetProperty("Twin").GetProperty("Url").GetString();

        Assert.Equal($"{listensOn}/api/", baseUrl);
        Assert.True(Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri) && uri.IsLoopback, baseUrl);
    }

    [Fact]
    [Trait("criterion", "AC-service-twin-8")]
    public async Task The_twin_started_on_its_own_with_its_own_settings_posts_and_reads_back_with_the_development_token()
    {
        var token = Settings("Suwstocks.Server", "appsettings.Development.json").GetProperty("Slack").GetProperty("Token").GetString()
            ?? "";
        var channel = Settings("Suwstocks.Twins", "appsettings.json")
            .GetProperty("Slack")
            .GetProperty("Channels")[0]
            .GetProperty("Id")
            .GetString()
            ?? "";
        await using var twin = RunningTwin.Start([$"--contentRoot={Path.Combine(RepositoryRoot.Path, "Suwstocks.Twins")}"]);
        var target = new SlackTarget(twin.SlackBaseAddress, token, channel);

        var posted = await SlackWire.PostMessageAsync(target, token, channel, "from local development");
        var history = await SlackWire.HistoryAsync(target, token, channel);

        Assert.True(posted.Ok);
        Assert.Equal(["from local development"], history.HistoryTexts);
    }

    [Fact]
    [Trait("criterion", "AC-service-twin-8")]
    public void One_command_starts_the_twin()
    {
        var justfile = File.ReadAllText(Path.Combine(RepositoryRoot.Path, "justfile"));

        Assert.Contains("\ntwin:\n    dotnet run --project Suwstocks.Twins\n", justfile, StringComparison.Ordinal);
    }
}
