using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Suwstocks.Server.WorkLog;

internal static class WorkLogServices
{
    public static IServiceCollection AddWorkLog(this IServiceCollection services, bool openOnStart)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<WorkLogStore>();
        if (openOnStart)
        {
            services.AddHostedService(provider => provider.GetRequiredService<WorkLogStore>());
        }
        return services;
    }
}
