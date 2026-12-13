using Suwstocks.Twins.AlphaVantage;
using Suwstocks.Twins.Anthropic;
using Suwstocks.Twins.Finnhub;
using Suwstocks.Twins.Logos;
using Suwstocks.Twins.OpenRouter;
using Suwstocks.Twins.Parallel;
using Suwstocks.Twins.Perplexity;
using Suwstocks.Twins.Sec;
using Suwstocks.Twins.Tiingo;

namespace Suwstocks.Twins.Api;

internal static class TwinApp
{
    public static WebApplication Build(
        string[] args,
        OpenRouterState? openRouter = null,
        TimeProvider? clock = null,
        AnthropicState? anthropic = null
    )
    {
        var builder = WebApplication.CreateBuilder(args);
        var twin = builder.Configuration.GetSection("Twin").Get<TwinOptions>() ?? new TwinOptions();
        builder.WebHost.UseUrls(twin.Url);
        builder.Services.AddSingleton(
            openRouter ?? OpenRouterState.From(builder.Configuration.GetSection("OpenRouter").Get<OpenRouterSeed>() ?? new OpenRouterSeed())
        );
        builder.Services.AddSingleton(
            anthropic ?? AnthropicState.From(builder.Configuration.GetSection("Anthropic").Get<AnthropicSeed>() ?? new AnthropicSeed())
        );
        var time = clock ?? TimeProvider.System;
        builder.Services.AddSingleton(new SecState(time, builder.Configuration.GetValue("Sec:RequestsPerSecond", 10)));
        builder.Services.AddSingleton<TiingoState>();
        builder.Services.AddSingleton<SecSeeds>();
        builder.Services.AddSingleton(new FinnhubState(time, builder.Configuration.GetValue("Finnhub:RequestsPerMinute", 60)));
        builder.Services.AddSingleton(new ParallelState(builder.Configuration.GetValue("Parallel:ApiKey", "")));
        builder.Services.AddSingleton(new PerplexityState(builder.Configuration.GetValue("Perplexity:ApiKey", "")));
        builder.Services.AddSingleton(new AlphaVantageState(time, builder.Configuration.GetValue("AlphaVantage:RequestsPerDay", 25)));
        builder.Services.AddSingleton(time);

        var app = builder.Build();
        app.MapGroup("/openrouter").MapOpenRouter();
        app.MapGroup("/anthropic").MapAnthropic();
        app.MapGroup("/sec").MapSec();
        app.MapGroup("/tiingo").MapTiingo();
        app.MapGroup("/logos").MapLogos();
        app.MapGroup("/finnhub").MapFinnhub();
        app.MapGroup("/parallel").MapParallel();
        app.MapGroup("/perplexity").MapPerplexity();
        app.MapGroup("/alphavantage").MapAlphaVantage();
        return app;
    }
}
