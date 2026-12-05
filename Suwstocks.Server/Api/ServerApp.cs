using Suwbackkit.Server;
using Suwstocks.Ontology;

namespace Suwstocks.Server.Api;

internal static class ServerApp
{
    public static WebApplication Build(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        builder.AddServerDefaults();
        builder.Services.AddOntology(builder.Configuration, migrateOnStart: !ServerDefaults.WritingOpenApiDocument);

        var app = builder.Build();
        app.MapServerDefaults();

        var api = app.MapGroup("/api");
        api.MapHealthStatus();
        api.MapCompanies();
        api.MapKnowledge();
        ActionEndpoints.Map(api);
        return app;
    }
}
