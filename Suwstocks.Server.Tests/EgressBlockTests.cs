using Microsoft.Extensions.DependencyInjection;

namespace Suwstocks.Server.Tests;

public sealed class EgressBlockTests(ClassServer server) : IClassFixture<ClassServer>
{
    [Theory]
    [InlineData("https://openrouter.ai/api/v1/chat/completions")]
    [InlineData("https://data.sec.gov/submissions/CIK0000320193.json")]
    [InlineData("http://10.0.0.5/anything")]
    [Trait("criterion", "AC-service-twin-6")]
    public async Task A_call_to_a_host_that_is_not_local_fails_at_once_and_the_message_points_at_the_twin(string address)
    {
        using var client = server.App.Services.GetRequiredService<IHttpClientFactory>().CreateClient();

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            client.GetAsync(address, TestContext.Current.CancellationToken)
        );

        Assert.Contains("at the twin", error.Message, StringComparison.Ordinal);
        Assert.Contains(address, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("criterion", "AC-service-twin-6")]
    public async Task A_call_to_the_twin_on_the_loopback_address_goes_through()
    {
        using var client = server.App.Services.GetRequiredService<IHttpClientFactory>().CreateClient();
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Suwstocks-tests");

        using var response = await client.GetAsync(
            new Uri(server.App.Twin.SecBaseAddress, "files/company_tickers.json"),
            TestContext.Current.CancellationToken
        );

        Assert.True(response.IsSuccessStatusCode);
    }
}
