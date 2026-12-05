using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Suwstocks.Twins.Api;
using Suwstocks.Twins.Slack;

namespace Suwstocks.Server.Tests;

internal sealed class TestApp : WebApplicationFactory<Program>
{
    public const string SlackToken = "test-slack-token";

    public RunningTwin Twin { get; } = RunningTwin.Start(new SlackState(SlackToken));

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Test");
        builder.ConfigureAppConfiguration(
            (_, configuration) =>
                configuration.AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["ConnectionStrings:Default"] = TestDatabase.ConnectionString,
                        ["Slack:BaseUrl"] = Twin.SlackBaseAddress.AbsoluteUri,
                        ["Slack:Token"] = SlackToken,
                    }
                )
        );
        builder.ConfigureServices(services =>
            services.ConfigureHttpClientDefaults(client => client.AddHttpMessageHandler(() => new LoopbackOnlyHandler()))
        );
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await Twin.DisposeAsync();
    }
}
