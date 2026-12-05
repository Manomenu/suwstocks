using Suwstocks.Twins.Slack;

namespace Suwstocks.Twins.Api;

internal static class TwinApp
{
    public static WebApplication Build(string[] args, SlackState? slack = null)
    {
        var builder = WebApplication.CreateBuilder(args);
        var twin = builder.Configuration.GetSection("Twin").Get<TwinOptions>() ?? new TwinOptions();
        builder.WebHost.UseUrls(twin.Url);
        builder.Services.AddSingleton(
            slack ?? SlackState.From(builder.Configuration.GetSection("Slack").Get<SlackSeed>() ?? new SlackSeed())
        );

        var app = builder.Build();
        app.MapGroup("/api").MapSlack();
        return app;
    }
}
