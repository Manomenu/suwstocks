using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Suwstocks.Twins.Api;
using Suwstocks.Twins.OpenRouter;

namespace Suwstocks.Server.Tests;

internal sealed class TestApp : WebApplicationFactory<Program>
{
    public const string OpenRouterKey = "test-openrouter-key";
    public const string Model = "test/model";

    private static readonly string[] RatesUncountedWhileResearchTestsStopTheClock =
    [
        "--Sec:RequestsPerSecond=0",
        "--Finnhub:RequestsPerMinute=0",
    ];

    public RunningTwin Twin { get; } =
        RunningTwin.Start(RatesUncountedWhileResearchTestsStopTheClock, new OpenRouterState(OpenRouterKey, [Model]));

    public static Dictionary<string, string?> PointedAt(RunningTwin twin) =>
        new()
        {
            ["OpenRouter:BaseUrl"] = twin.OpenRouterBaseAddress.AbsoluteUri,
            ["Sec:BaseUrl"] = twin.SecBaseAddress.AbsoluteUri,
            ["Sec:DataUrl"] = twin.SecDataAddress.AbsoluteUri,
            ["Tiingo:BaseUrl"] = twin.TiingoBaseAddress.AbsoluteUri,
            ["Logos:BaseUrl"] = twin.LogoBaseAddress.AbsoluteUri,
            ["Finnhub:BaseUrl"] = twin.FinnhubBaseAddress.AbsoluteUri,
            ["French:BaseUrl"] = twin.FrenchBaseAddress.AbsoluteUri,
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
                            ["Sec:UserAgent"] = "Suwstocks tests",
                            ["Tiingo:ApiKey"] = "test-tiingo-key",
                            ["Finnhub:ApiKey"] = "test-finnhub-key",
                            ["AlphaVantage:ApiKey"] = "test-alpha-vantage-key",
                            ["MorningRun:Enabled"] = "false",
                            ["Basics:Enabled"] = "false",
                            ["Research:Budgets:Light:First"] = "0.02",
                            ["Research:Budgets:Light:Daily"] = "0.005",
                            ["Research:Budgets:Recommended:First"] = "0.05",
                            ["Research:Budgets:Recommended:Daily"] = "0.02",
                            ["Research:Budgets:Extended:First"] = "0.15",
                            ["Research:Budgets:Extended:Daily"] = "0.05",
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
