using Suwbackkit.Server;
using Suwstocks.Ontology;
using Suwstocks.Server.Logos;
using Suwstocks.Server.Mcp;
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
    ];

    public static WebApplication Build(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        builder.AddServerDefaults();
        builder.Services.AddOntology(builder.Configuration, migrateOnStart: !ServerDefaults.WritingOpenApiDocument);
        builder.Services.AddMcpDoor(Reads);
        builder.Services.AddHttpContextAccessor();
        builder
            .Services.AddOptions<ConnectionOptions>()
            .BindConfiguration(ConnectionOptions.Section)
            .Validate(ConnectionOptions.IsValid, ConnectionOptions.Invalid)
            .ValidateOnStart();
        builder.Services.AddOptions<DebugOptions>().BindConfiguration(DebugOptions.Section);
        builder.Services.AddResearch();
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
        api.MapWorkLog();
        ActionEndpoints.Map(api);
        app.MapMcpDoor();
        return app;
    }
}
