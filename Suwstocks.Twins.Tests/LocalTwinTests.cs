using System.Net;
using System.Text.Json;
using Suwstocks.Twins.Api;
using Suwstocks.Twins.Tests.OpenRouter;
using Suwstocks.Twins.Tests.Parallel;
using Suwstocks.Twins.Tests.Perplexity;
using Suwstocks.Twins.Tests.Sec;

namespace Suwstocks.Twins.Tests;

public sealed class LocalTwinTests
{
    private static JsonElement Settings(string project, string file) =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(RepositoryRoot.Path, project, file))).RootElement;

    private static JsonElement Development(string section) =>
        Settings("Suwstocks.Server", "appsettings.Development.json").GetProperty(section);

    private static string ListensOn =>
        Settings("Suwstocks.Twins", "appsettings.json").GetProperty("Twin").GetProperty("Url").GetString() ?? "";

    [Theory]
    [InlineData("OpenRouter", "BaseUrl", "/openrouter/api/v1/")]
    [InlineData("Sec", "BaseUrl", "/sec/www/")]
    [InlineData("Sec", "DataUrl", "/sec/data/")]
    [InlineData("Parallel", "BaseUrl", "/parallel/")]
    [InlineData("Perplexity", "BaseUrl", "/perplexity/")]
    [InlineData("AlphaVantage", "BaseUrl", "/alphavantage/")]
    [Trait("criterion", "AC-service-twin-8")]
    public void The_development_configuration_points_every_service_at_the_address_the_twin_listens_on(
        string section,
        string key,
        string path
    )
    {
        var address = Development(section).GetProperty(key).GetString();

        Assert.Equal($"{ListensOn}{path}", address);
        Assert.True(Uri.TryCreate(address, UriKind.Absolute, out var uri) && uri.IsLoopback, address);
    }

    [Fact]
    [Trait("criterion", "AC-service-twin-8")]
    public async Task The_twin_started_on_its_own_with_its_own_settings_answers_the_development_keys_model_and_user_agent()
    {
        var key = Development("OpenRouter").GetProperty("ApiKey").GetString();
        var model = Settings("Suwstocks.Server", "appsettings.json").GetProperty("OpenRouter").GetProperty("Model").GetString() ?? "";
        var userAgent = Development("Sec").GetProperty("UserAgent").GetString() ?? "";
        await using var twin = RunningTwin.Start([$"--contentRoot={Path.Combine(RepositoryRoot.Path, "Suwstocks.Twins")}"]);
        var openRouter = new OpenRouterTarget(twin.OpenRouterBaseAddress, key ?? "", model, _ => { });
        var sec = new SecTarget(twin.SecBaseAddress, twin.SecDataAddress, userAgent, "HLVD", 9000001);

        var answer = await OpenRouterWire.CompleteAsync(
            openRouter,
            key,
            new { model, messages = new[] { new { role = "user", content = "from local development" } } }
        );
        var tickers = await SecWire.TickersAsync(sec, userAgent);
        var parallelKey = Development("Parallel").GetProperty("ApiKey").GetString() ?? "";
        var searched = await ParallelWire.SearchAsync(
            new ParallelTarget(twin.ParallelBaseAddress, parallelKey),
            parallelKey,
            ParallelWire.Search("from local development", 5)
        );
        var perplexityKey = Development("Perplexity").GetProperty("ApiKey").GetString() ?? "";
        var perplexity = await PerplexityWire.SearchAsync(
            new PerplexityTarget(twin.PerplexityBaseAddress, perplexityKey),
            perplexityKey,
            PerplexityWire.Search("from local development", 5)
        );

        Assert.Equal(HttpStatusCode.OK, answer.Status);
        Assert.Equal(HttpStatusCode.OK, tickers.Status);
        Assert.Equal(HttpStatusCode.OK, searched.Status);
        Assert.Equal(HttpStatusCode.OK, perplexity.Status);
    }

    [Fact]
    [Trait("criterion", "AC-service-twin-8")]
    public void One_command_starts_the_twins_and_the_local_stack_starts_them_unless_the_owner_chooses_the_real_services()
    {
        var justfile = File.ReadAllText(Path.Combine(RepositoryRoot.Path, "justfile"));
        var stack = File.ReadAllText(Path.Combine(RepositoryRoot.Path, "tmux-dev", "stack.sh"));

        Assert.Contains("\ntwin:\n    dotnet run --project Suwstocks.Twins\n", justfile, StringComparison.Ordinal);
        Assert.Contains("source .env; fi; set +a; exec just twin", stack, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("criterion", "AC-service-twin-8")]
    public async Task The_twin_accepts_the_real_key_the_server_takes_from_env_so_the_twin_choice_still_answers()
    {
        var model = Settings("Suwstocks.Server", "appsettings.json").GetProperty("OpenRouter").GetProperty("Model").GetString() ?? "";
        const string realKey = "sk-or-from-env";
        await using var twin = RunningTwin.Start([
            $"--contentRoot={Path.Combine(RepositoryRoot.Path, "Suwstocks.Twins")}",
            $"--OpenRouter:ApiKey={realKey}",
        ]);
        var openRouter = new OpenRouterTarget(twin.OpenRouterBaseAddress, realKey, model, _ => { });

        var answer = await OpenRouterWire.CompleteAsync(
            openRouter,
            realKey,
            new { model, messages = new[] { new { role = "user", content = "with the owner's real key in .env" } } }
        );

        Assert.Equal(HttpStatusCode.OK, answer.Status);
    }
}
