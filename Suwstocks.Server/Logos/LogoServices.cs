namespace Suwstocks.Server.Logos;

internal static class LogoServices
{
    public static IServiceCollection AddLogos(this IServiceCollection services)
    {
        services.AddOptions<LogoOptions>().BindConfiguration("Logos").ValidateDataAnnotations().ValidateOnStart();
        services.AddSingleton<RecentLogos>();
        services.AddHttpClient<LogoClient>(client => client.Timeout = TimeSpan.FromSeconds(10));
        return services;
    }
}
