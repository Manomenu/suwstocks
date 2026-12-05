using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Suwstocks.Twins.Slack;

namespace Suwstocks.Twins.Api;

internal sealed class RunningTwin : IAsyncDisposable
{
    private readonly WebApplication app;

    private RunningTwin(WebApplication app, Uri slackBaseAddress, SlackState slack)
    {
        this.app = app;
        SlackBaseAddress = slackBaseAddress;
        Slack = slack;
    }

    public Uri SlackBaseAddress { get; }

    public SlackState Slack { get; }

    public static Task RunUntilStoppedAsync(string[] arguments) => TwinApp.Build(arguments).RunAsync();

    public static RunningTwin Start(SlackState slack) => Start([], slack);

    public static RunningTwin Start(IEnumerable<string> arguments, SlackState? slack = null)
    {
        string[] fixedArguments = ["--Twin:Url=http://127.0.0.1:0", "--Logging:LogLevel:Default=Warning"];
        var app = TwinApp.Build([.. fixedArguments, .. arguments], slack);
        app.Start();
        var address = (app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()?.Addresses ?? []).Single();
        return new RunningTwin(app, new Uri(new Uri(address), "api/"), app.Services.GetRequiredService<SlackState>());
    }

    public ValueTask DisposeAsync() => app.DisposeAsync();
}
