using Microsoft.Extensions.Options;

namespace Suwstocks.Server.Slack;

internal static class SlackRegistration
{
    public static IServiceCollection AddSlack(this IServiceCollection services)
    {
        services.AddOptions<SlackOptions>().BindConfiguration("Slack").ValidateDataAnnotations().ValidateOnStart();
        services.AddHttpClient<SlackClient>(
            (provider, client) =>
            {
                client.BaseAddress = new Uri(provider.GetRequiredService<IOptions<SlackOptions>>().Value.BaseUrl);
                client.Timeout = TimeSpan.FromSeconds(10);
            }
        );
        return services;
    }
}
