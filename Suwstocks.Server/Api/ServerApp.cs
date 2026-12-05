using Suwbackkit.Server;
using Suwstocks.Ontology;
using Suwstocks.Server.Mcp;
using Suwstocks.Server.Research;

namespace Suwstocks.Server.Api;

internal static class ServerApp
{
    public static readonly IReadOnlyList<ReadTool> Reads =
    [
        .. CompanyEndpoints.Reads,
        .. KnowledgeEndpoints.Reads,
        .. ThesisEndpoints.Reads,
    ];

    public static WebApplication Build(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        builder.AddServerDefaults();
        builder.Services.AddOntology(builder.Configuration, migrateOnStart: !ServerDefaults.WritingOpenApiDocument);
        builder.Services.AddMcpDoor(Reads);
        builder.Services.AddResearch();

        var app = builder.Build();
        app.MapServerDefaults();

        var api = app.MapGroup("/api");
        api.MapHealthStatus();
        api.MapCompanies();
        api.MapKnowledge();
        api.MapThesis();
        ActionEndpoints.Map(api);
        app.MapMcpDoor();
        return app;
    }
}
