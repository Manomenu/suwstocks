using System.Net;
using Suwbackkit.Server;

namespace Suwstocks.Server.Basics;

internal static class BasicsServices
{
    public static IServiceCollection AddBasics(this IServiceCollection services)
    {
        services.AddOptions<FrenchOptions>().BindConfiguration("French").ValidateDataAnnotations().ValidateOnStart();
        services.AddOptions<AlphaVantageOptions>().BindConfiguration("AlphaVantage").ValidateDataAnnotations().ValidateOnStart();
        services
            .AddOptions<BasicsOptions>()
            .BindConfiguration(BasicsOptions.Section)
            .Validate(basics => basics.Interval > TimeSpan.Zero, "Basics:Interval must be above zero")
            .ValidateOnStart();
        services
            .AddHttpClient<FrenchClient>(client => client.Timeout = TimeSpan.FromSeconds(30))
            .ConfigurePrimaryHttpMessageHandler(() =>
                new SocketsHttpHandler { AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate }
            );
        services.AddHttpClient<AlphaVantageClient>(client => client.Timeout = TimeSpan.FromSeconds(30)).RemoveAllLoggers();
        services.AddSingleton<ForecastPace>();
        services.AddSingleton<IssuanceBreakpointsSource>();
        services.AddTransient<BasicsChecker>();
        if (!ServerDefaults.WritingOpenApiDocument)
        {
            services.AddHostedService<BasicsWatcher>();
        }
        return services;
    }
}
