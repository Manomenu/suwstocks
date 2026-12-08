using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Suwstocks.Server.WorkLog;

internal static class WorkLogServices
{
    public static IServiceCollection AddWorkLog(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<WorkLogStore>();
        return services;
    }
}
