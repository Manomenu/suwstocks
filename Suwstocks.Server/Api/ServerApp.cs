using Suwbackkit.Server;
using Suwstocks.Ontology;
using Suwstocks.Server.Mcp;

namespace Suwstocks.Server.Api;

internal static class ServerApp
{
    public static readonly IReadOnlyList<ReadTool> Reads = [.. CompanyEndpoints.Reads, .. KnowledgeEndpoints.Reads];

    public static WebApplication Build(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        builder.AddServerDefaults();
        builder.Services.AddOntology(builder.Configuration, migrateOnStart: !ServerDefaults.WritingOpenApiDocument);
        builder.Services.AddMcpDoor(Reads);

        var app = builder.Build();
        app.MapServerDefaults();

        var api = app.MapGroup("/api");
        api.MapHealthStatus();
        api.MapCompanies();
        api.MapKnowledge();
        ActionEndpoints.Map(api);
        app.MapMcpDoor();
        return app;
    }
}
