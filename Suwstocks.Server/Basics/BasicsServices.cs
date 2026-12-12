using Suwbackkit.Server;

namespace Suwstocks.Server.Basics;

internal static class BasicsServices
{
    public static IServiceCollection AddBasics(this IServiceCollection services)
    {
        services
            .AddOptions<BasicsOptions>()
            .BindConfiguration(BasicsOptions.Section)
            .Validate(basics => basics.Interval > TimeSpan.Zero, "Basics:Interval must be above zero")
            .ValidateOnStart();
        services.AddSingleton<IssuanceBreakpointsSource>();
        services.AddTransient<BasicsChecker>();
        if (!ServerDefaults.WritingOpenApiDocument)
        {
            services.AddHostedService<BasicsWatcher>();
        }
        return services;
    }
}
