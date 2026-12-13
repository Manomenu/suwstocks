using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Suwstocks.Twins.Anthropic;
using Suwstocks.Twins.Api;
using Suwstocks.Twins.OpenRouter;

namespace Suwstocks.Server.Tests;

internal sealed class TestApp : WebApplicationFactory<Program>
{
    public const string OpenRouterKey = "test-openrouter-key";
    public const string Model = "test/model";
    public const string ParallelKey = "test-parallel-key";
    public const string PerplexityKey = "test-perplexity-key";
    public const string AnthropicKey = "test-anthropic-key";
    public const string ClaudeModel = "claude-opus-5-5";

    private static readonly string[] RatesUncountedWhileResearchTestsStopTheClock =
    [
        "--Sec:RequestsPerSecond=0",
        "--Finnhub:RequestsPerMinute=0",
        "--AlphaVantage:RequestsPerDay=0",
    ];

    public RunningTwin Twin { get; } =
        RunningTwin.Start(
            [.. RatesUncountedWhileResearchTestsStopTheClock, $"--Parallel:ApiKey={ParallelKey}", $"--Perplexity:ApiKey={PerplexityKey}"],
            new OpenRouterState(OpenRouterKey, [Model]),
            anthropic: new AnthropicState(AnthropicKey, [ClaudeModel])
        );

    public static Dictionary<string, string?> PointedAt(RunningTwin twin) =>
        new()
        {
            ["OpenRouter:BaseUrl"] = twin.OpenRouterBaseAddress.AbsoluteUri,
            ["Anthropic:BaseUrl"] = twin.AnthropicBaseAddress.AbsoluteUri,
            ["Anthropic:PricesUrl"] = new Uri(twin.OpenRouterBaseAddress, "models").AbsoluteUri,
            ["Sec:BaseUrl"] = twin.SecBaseAddress.AbsoluteUri,
            ["Sec:DataUrl"] = twin.SecDataAddress.AbsoluteUri,
            ["Tiingo:BaseUrl"] = twin.TiingoBaseAddress.AbsoluteUri,
            ["Logos:BaseUrl"] = twin.LogoBaseAddress.AbsoluteUri,
            ["Finnhub:BaseUrl"] = twin.FinnhubBaseAddress.AbsoluteUri,
            ["Parallel:BaseUrl"] = twin.ParallelBaseAddress.AbsoluteUri,
            ["Perplexity:BaseUrl"] = twin.PerplexityBaseAddress.AbsoluteUri,
            ["AlphaVantage:BaseUrl"] = twin.AlphaVantageBaseAddress.AbsoluteUri,
        };

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Test");
        builder.ConfigureAppConfiguration(
            (_, configuration) =>
                configuration
                    .AddInMemoryCollection(
                        new Dictionary<string, string?>
                        {
                            ["ConnectionStrings:Default"] = TestDatabase.ConnectionString,
                            ["ConnectionStrings:WorkLog"] = TestDatabase.ConnectionString,
                            ["OpenRouter:ApiKey"] = OpenRouterKey,
                            ["OpenRouter:Model"] = Model,
                            [$"OpenRouter:Names:{Model}"] = "Test Model",
                            ["Anthropic:ApiKey"] = AnthropicKey,
                            ["Anthropic:Model"] = ClaudeModel,
                            ["Anthropic:MaxRetries"] = "0",
                            ["Sec:UserAgent"] = "Suwstocks tests",
                            ["Tiingo:ApiKey"] = "test-tiingo-key",
                            ["Finnhub:ApiKey"] = "test-finnhub-key",
                            ["Parallel:ApiKey"] = ParallelKey,
                            ["Perplexity:ApiKey"] = PerplexityKey,
                            ["AlphaVantage:ApiKey"] = "test-alphavantage-key",
                            ["MorningRun:Enabled"] = "false",
                            ["Basics:Enabled"] = "false",
                            ["Research:Budgets:OpenRouter:Light:First"] = "0.02",
                            ["Research:Budgets:OpenRouter:Light:Daily"] = "0.005",
                            ["Research:Budgets:OpenRouter:Recommended:First"] = "0.05",
                            ["Research:Budgets:OpenRouter:Recommended:Daily"] = "0.02",
                            ["Research:Budgets:OpenRouter:Extended:First"] = "0.15",
                            ["Research:Budgets:OpenRouter:Extended:Daily"] = "0.05",
                        }
                    )
                    .AddInMemoryCollection(PointedAt(Twin))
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
