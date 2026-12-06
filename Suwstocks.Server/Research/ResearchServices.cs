using System.Net;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Suwbackkit.Server;
using Suwstocks.Ontology.Companies;

namespace Suwstocks.Server.Research;

internal static class ResearchServices
{
    public static IServiceCollection AddResearch(this IServiceCollection services)
    {
        services.AddOptions<OpenRouterOptions>().BindConfiguration("OpenRouter").ValidateDataAnnotations().ValidateOnStart();
        services.AddOptions<SecOptions>().BindConfiguration("Sec").ValidateDataAnnotations().ValidateOnStart();
        services.AddHttpClient<OpenRouterClient>(
            (provider, client) =>
            {
                client.BaseAddress = new Uri(provider.GetRequiredService<IOptions<OpenRouterOptions>>().Value.BaseUrl);
                client.Timeout = TimeSpan.FromMinutes(2);
            }
        );
        services.AddSingleton<SecPace>();
        services.AddTransient<SecPaceHandler>();
        services
            .AddHttpClient<SecClient>(client => client.Timeout = TimeSpan.FromSeconds(30))
            .ConfigurePrimaryHttpMessageHandler(() =>
                new SocketsHttpHandler { AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate }
            )
            .AddHttpMessageHandler<SecPaceHandler>();
        services.AddOptions<TiingoOptions>().BindConfiguration("Tiingo").ValidateDataAnnotations().ValidateOnStart();
        services.AddHttpClient<TiingoClient>(client => client.Timeout = TimeSpan.FromSeconds(30));
        services.AddOptions<FinnhubOptions>().BindConfiguration("Finnhub").ValidateDataAnnotations().ValidateOnStart();
        services.AddSingleton<NewsPace>();
        services.AddSingleton<WebSearchBudget>();
        services.AddTransient<NewsPaceHandler>();
        services.AddHttpClient<FinnhubClient>(client => client.Timeout = TimeSpan.FromSeconds(30)).AddHttpMessageHandler<NewsPaceHandler>();
        services.AddOptions<ResearchOptions>().BindConfiguration("Research").ValidateDataAnnotations().ValidateOnStart();
        services
            .AddOptions<MorningRunOptions>()
            .BindConfiguration("MorningRun")
            .Validate(morning => TimeZoneInfo.TryFindSystemTimeZoneById(morning.TimeZone, out _), "MorningRun:TimeZone names no time zone")
            .ValidateOnStart();
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<MorningClock>();
        services.AddTransient<Researcher>();
        services.AddMemoryCache();
        services.AddTransient<ListedCompanies>();
        services.AddSingleton<NameOfListed>(provider =>
            (ticker, cancellationToken) => provider.GetRequiredService<ListedCompanies>().NameOfAsync(ticker, cancellationToken)
        );
        if (!ServerDefaults.WritingOpenApiDocument)
        {
            services.AddHostedService<ResearchWorker>();
            services.AddHostedService<MorningRun>();
        }
        return services;
    }
}
