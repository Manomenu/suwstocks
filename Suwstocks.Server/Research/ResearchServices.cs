using System.Diagnostics;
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
        services
            .AddOptions<OpenRouterOptions>()
            .BindConfiguration("OpenRouter")
            .ValidateDataAnnotations()
            .Validate(openRouter => openRouter.ModelKnown, "OpenRouter:Model has no name: add it under OpenRouter:Names")
            .ValidateOnStart();
        services.AddOptions<SecOptions>().BindConfiguration("Sec").ValidateDataAnnotations().ValidateOnStart();
        services.AddHttpClient<OpenRouterClient>(
            (provider, client) =>
            {
                client.BaseAddress = new Uri(provider.GetRequiredService<IOptions<OpenRouterOptions>>().Value.BaseUrl);
                client.Timeout = TimeSpan.FromMinutes(2);
            }
        );
        services
            .AddOptions<AnthropicOptions>()
            .BindConfiguration("Anthropic")
            .ValidateDataAnnotations()
            .Validate(
                anthropic => anthropic.ModelKnown,
                "Anthropic:Model has no Name and PricedAs: add them under Anthropic:Models, named by the model"
            )
            .ValidateOnStart();
        services.AddHttpClient<ClaudeClient>(client => client.Timeout = TimeSpan.FromMinutes(10));
        services.AddHttpClient(ModelPrices.Client, client => client.Timeout = TimeSpan.FromSeconds(30));
        services.AddSingleton<ModelPrices>();
        services.AddTransient<IResearchModel>(provider =>
            provider.GetRequiredService<IOptions<ResearchOptions>>().Value.Model switch
            {
                ResearchModel.Claude => provider.GetRequiredService<ClaudeClient>(),
                ResearchModel.OpenRouter => provider.GetRequiredService<OpenRouterClient>(),
                _ => throw new UnreachableException("Research:Model names no model."),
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
        services
            .AddHttpClient<WebDocuments>(client =>
            {
                client.Timeout = TimeSpan.FromSeconds(30);
                client.DefaultRequestHeaders.UserAgent.ParseAdd("Suwstocks/1.0");
            })
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { ConnectCallback = PublicAddresses.ConnectAsync });
        services.AddOptions<TiingoOptions>().BindConfiguration("Tiingo").ValidateDataAnnotations().ValidateOnStart();
        services.AddHttpClient<TiingoClient>(client => client.Timeout = TimeSpan.FromSeconds(30));
        services.AddOptions<FinnhubOptions>().BindConfiguration("Finnhub").ValidateDataAnnotations().ValidateOnStart();
        services.AddSingleton<NewsPace>();
        services.AddTransient<NewsPaceHandler>();
        services.AddHttpClient<FinnhubClient>(client => client.Timeout = TimeSpan.FromSeconds(30)).AddHttpMessageHandler<NewsPaceHandler>();
        services.AddOptions<ParallelOptions>().BindConfiguration("Parallel").ValidateDataAnnotations().ValidateOnStart();
        services.AddHttpClient<ParallelClient>(client => client.Timeout = TimeSpan.FromSeconds(30));
        services.AddOptions<PerplexityOptions>().BindConfiguration("Perplexity").ValidateDataAnnotations().ValidateOnStart();
        services.AddHttpClient<PerplexityClient>(client => client.Timeout = TimeSpan.FromSeconds(30));
        services.AddTransient<IWebSearch>(provider =>
            provider.GetRequiredService<IOptions<ResearchOptions>>().Value.Search switch
            {
                SearchEngine.Parallel => provider.GetRequiredService<ParallelClient>(),
                SearchEngine.Perplexity => provider.GetRequiredService<PerplexityClient>(),
                _ => throw new UnreachableException("Research:Search names no search."),
            }
        );
        services.AddOptions<AlphaVantageOptions>().BindConfiguration("AlphaVantage").ValidateDataAnnotations().ValidateOnStart();
        services.AddHttpClient<AlphaVantageClient>(client => client.Timeout = TimeSpan.FromSeconds(30));
        services
            .AddOptions<ResearchOptions>()
            .BindConfiguration("Research")
            .ValidateDataAnnotations()
            .Validate(
                research => research.EveryBudgetSet,
                "Research:Budgets of the chosen Research:Model needs First and Daily above zero for Light, Recommended and Extended"
            )
            .ValidateOnStart();
        services
            .AddOptions<MorningRunOptions>()
            .BindConfiguration("MorningRun")
            .Validate(morning => TimeZoneInfo.TryFindSystemTimeZoneById(morning.TimeZone, out _), "MorningRun:TimeZone names no time zone")
            .ValidateOnStart();
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<MorningClock>();
        services.AddSingleton<MorningStart>();
        services.AddTransient<Researcher>();
        services.AddTransient<InsiderTrades>();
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
