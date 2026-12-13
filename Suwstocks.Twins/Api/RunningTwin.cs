using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Suwstocks.Twins.AlphaVantage;
using Suwstocks.Twins.Anthropic;
using Suwstocks.Twins.Finnhub;
using Suwstocks.Twins.OpenRouter;
using Suwstocks.Twins.Parallel;
using Suwstocks.Twins.Perplexity;
using Suwstocks.Twins.Sec;
using Suwstocks.Twins.Tiingo;

namespace Suwstocks.Twins.Api;

internal sealed class RunningTwin : IAsyncDisposable
{
    private readonly WebApplication app;

    private RunningTwin(WebApplication app, Uri address)
    {
        this.app = app;
        OpenRouterBaseAddress = new Uri(address, "openrouter/api/v1/");
        AnthropicBaseAddress = new Uri(address, "anthropic/");
        SecBaseAddress = new Uri(address, "sec/www/");
        SecDataAddress = new Uri(address, "sec/data/");
        TiingoBaseAddress = new Uri(address, "tiingo/");
        LogoBaseAddress = new Uri(address, "logos/");
        FinnhubBaseAddress = new Uri(address, "finnhub/api/v1/");
        ParallelBaseAddress = new Uri(address, "parallel/");
        PerplexityBaseAddress = new Uri(address, "perplexity/");
        AlphaVantageBaseAddress = new Uri(address, "alphavantage/");
    }

    public Uri AnthropicBaseAddress { get; }

    public AnthropicState Anthropic => app.Services.GetRequiredService<AnthropicState>();

    public Uri TiingoBaseAddress { get; }

    public Uri LogoBaseAddress { get; }

    public Uri FinnhubBaseAddress { get; }

    public Uri AlphaVantageBaseAddress { get; }

    public AlphaVantageState AlphaVantage => app.Services.GetRequiredService<AlphaVantageState>();

    public SecSeeds SecSeeds => app.Services.GetRequiredService<SecSeeds>();

    public FinnhubState Finnhub => app.Services.GetRequiredService<FinnhubState>();

    public Uri ParallelBaseAddress { get; }

    public ParallelState Parallel => app.Services.GetRequiredService<ParallelState>();

    public Uri PerplexityBaseAddress { get; }

    public PerplexityState Perplexity => app.Services.GetRequiredService<PerplexityState>();

    public TiingoState Tiingo => app.Services.GetRequiredService<TiingoState>();

    public Uri OpenRouterBaseAddress { get; }

    public Uri SecBaseAddress { get; }

    public Uri SecDataAddress { get; }

    public OpenRouterState OpenRouter => app.Services.GetRequiredService<OpenRouterState>();

    public SecState Sec => app.Services.GetRequiredService<SecState>();

    public static Task RunUntilStoppedAsync(string[] arguments) => TwinApp.Build(arguments).RunAsync();

    public static RunningTwin Start(OpenRouterState openRouter) => Start([], openRouter);

    public static RunningTwin Start(
        IEnumerable<string> arguments,
        OpenRouterState? openRouter = null,
        TimeProvider? clock = null,
        AnthropicState? anthropic = null
    )
    {
        string[] fixedArguments = ["--Twin:Url=http://127.0.0.1:0", "--Logging:LogLevel:Default=Warning"];
        var app = TwinApp.Build([.. fixedArguments, .. arguments], openRouter, clock, anthropic);
        app.Start();
        var address = (app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()?.Addresses ?? []).Single();
        return new RunningTwin(app, new Uri(address));
    }

    public ValueTask DisposeAsync() => app.DisposeAsync();
}
