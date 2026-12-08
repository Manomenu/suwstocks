using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Suwstocks.Server.WorkLog;

internal static class WorkLogServices
{
    public static IServiceCollection AddWorkLog(this IServiceCollection services)
    {
        services.AddOptions<WorkLogOptions>().BindConfiguration(WorkLogOptions.Section).ValidateDataAnnotations().ValidateOnStart();
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<WorkLogFiles>();
        return services;
    }
}
