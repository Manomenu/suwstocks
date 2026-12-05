using Microsoft.Extensions.Options;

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
        services.AddHttpClient<SecClient>(client => client.Timeout = TimeSpan.FromSeconds(30));
        return services;
    }
}
