using Suwstocks.Twins.Logos;
using Suwstocks.Twins.OpenRouter;
using Suwstocks.Twins.Sec;
using Suwstocks.Twins.Tiingo;

namespace Suwstocks.Twins.Api;

internal static class TwinApp
{
    public static WebApplication Build(string[] args, OpenRouterState? openRouter = null)
    {
        var builder = WebApplication.CreateBuilder(args);
        var twin = builder.Configuration.GetSection("Twin").Get<TwinOptions>() ?? new TwinOptions();
        builder.WebHost.UseUrls(twin.Url);
        builder.Services.AddSingleton(
            openRouter ?? OpenRouterState.From(builder.Configuration.GetSection("OpenRouter").Get<OpenRouterSeed>() ?? new OpenRouterSeed())
        );
        builder.Services.AddSingleton<SecState>();
        builder.Services.AddSingleton<TiingoState>();
        builder.Services.AddSingleton(TimeProvider.System);

        var app = builder.Build();
        app.MapGroup("/openrouter").MapOpenRouter();
        app.MapGroup("/sec").MapSec();
        app.MapGroup("/tiingo").MapTiingo();
        app.MapGroup("/logos").MapLogos();
        return app;
    }
}
