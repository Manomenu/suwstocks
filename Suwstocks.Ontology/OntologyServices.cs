using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Suwbackkit.Postgres;
using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Companies;

namespace Suwstocks.Ontology;

public static class OntologyServices
{
    public static IServiceCollection AddOntology(this IServiceCollection services, IConfiguration configuration, bool migrateOnStart)
    {
        services.AddDatabase(configuration, migrateOnStart);
        services.AddSingleton<ActionPipeline>();
        services.AddSingleton<ActionRegistry>();
        services.AddSingleton<Journal>();
        services.AddSingleton<CompanyStore>();
        services.AddSingleton<RegisteredAction, StartFollowingCompany>();
        services.AddSingleton<RegisteredAction, StopFollowingCompany>();
        return services;
    }
}
