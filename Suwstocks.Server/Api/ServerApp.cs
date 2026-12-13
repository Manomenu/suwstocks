using Microsoft.Extensions.Options;
using Suwbackkit.Server;
using Suwstocks.Ontology;
using Suwstocks.Server.Basics;
using Suwstocks.Server.Logos;
using Suwstocks.Server.Mcp;
using Suwstocks.Server.Replay;
using Suwstocks.Server.Research;
using Suwstocks.Server.WorkLog;

namespace Suwstocks.Server.Api;

internal static class ServerApp
{
    public static readonly IReadOnlyList<ReadTool> Reads =
    [
        .. CompanyEndpoints.Reads,
        .. ListedCompanyEndpoints.Reads,
        .. KnowledgeEndpoints.Reads,
        .. ThesisEndpoints.Reads,
        .. ResearchEndpoints.Reads,
        .. ThreadEndpoints.Reads,
        .. PriceEndpoints.Reads,
        .. ConnectionEndpoints.Reads,
        .. WorkLogEndpoints.Reads,
        .. BasicsEndpoints.Reads,
    ];

    public static WebApplication Build(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        builder.AddServerDefaults();
        var replay = Replaying(builder.Configuration);
        if (replay)
        {
            builder.Configuration["MorningRun:Enabled"] = "false";
            builder.Services.AddSingleton<ReplayDays>();
            builder.Services.AddSingleton<TimeProvider>(provider => new ReplayClock(
                provider.GetRequiredService<ReplayDays>(),
                TimeSpan.FromDays(1)
                    - provider.GetRequiredService<IOptions<MorningRunOptions>>().Value.Time.ToTimeSpan()
                    - TimeSpan.FromSeconds(1)
            ));
        }
        builder.Services.AddOntology(builder.Configuration, migrateOnStart: !ServerDefaults.WritingOpenApiDocument);
        if (replay && !ServerDefaults.WritingOpenApiDocument)
        {
            builder.Services.AddHostedService<ReplayLoad>();
        }
        builder.Services.AddMcpDoor(Reads, replay ? ReplayEndpoints.Tools : []);
        builder.Services.AddHttpContextAccessor();
        builder
            .Services.AddOptions<ConnectionOptions>()
            .BindConfiguration(ConnectionOptions.Section)
            .Validate(ConnectionOptions.IsValid, ConnectionOptions.Invalid)
            .ValidateOnStart();
        builder.Services.AddOptions<DebugOptions>().BindConfiguration(DebugOptions.Section);
        builder.Services.AddOptions<ReplayOptions>().BindConfiguration(ReplayOptions.Section);
        if (replay || ServerDefaults.WritingOpenApiDocument)
        {
            builder.Services.AddTransient<ReplaySteps>();
        }
        builder.Services.AddResearch();
        builder.Services.AddBasics();
        builder.Services.AddLogos();
        builder.Services.AddWorkLog(openOnStart: !ServerDefaults.WritingOpenApiDocument);

        var app = builder.Build();
        app.MapServerDefaults();

        var api = app.MapGroup("/api");
        api.MapHealthStatus();
        api.MapCompanies();
        api.MapListedCompanies();
        api.MapCompanyLogos();
        api.MapKnowledge();
        api.MapThesis();
        api.MapResearch();
        api.MapThreads();
        api.MapPrices();
        api.MapConnection();
        api.MapClock();
        api.MapDebug();
        if (replay || ServerDefaults.WritingOpenApiDocument)
        {
            api.MapReplay();
        }
        api.MapWorkLog();
        api.MapBasics();
        ActionEndpoints.Map(api);
        app.MapMcpDoor();
        return app;
    }

    private static bool Replaying(IConfiguration configuration)
    {
        var replay = configuration.GetValue<bool>($"{ReplayOptions.Section}:{nameof(ReplayOptions.Enabled)}");
        var debug = configuration.GetValue<bool>($"{DebugOptions.Section}:{nameof(DebugOptions.Enabled)}");
        return replay && !debug
            ? throw new InvalidOperationException(
                "Replay:Enabled needs Debug:Enabled: the history replay is a tool of the debug mode, so turn the debug mode on or the replay off."
            )
            : replay;
    }
}
