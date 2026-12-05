using System.Net.Http.Json;
using System.Text.Json;

namespace Suwstocks.Server.Tests.Connection;

public sealed class ConnectionTests(TestDatabase database, ClassServer server) : IClassFixture<ClassServer>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task An_app_reached_on_a_loopback_host_is_self_hosted_and_its_mcp_door_is_at_that_host()
    {
        using var client = server.App.CreateClient();

        var connection = await ReadAsync(client);

        Assert.Equal(("http://localhost/mcp", "self-hosted"), connection);
    }

    [Fact]
    public async Task An_app_reached_on_another_host_is_deployed_and_its_mcp_door_is_at_that_host()
    {
        using var client = server.App.CreateClient();
        client.DefaultRequestHeaders.Host = "suwstocks.example.com";

        var connection = await ReadAsync(client);

        Assert.Equal(("http://suwstocks.example.com/mcp", "deployed"), connection);
    }

    [Fact]
    public async Task A_configured_public_address_wins_over_the_host_the_request_came_to()
    {
        database.SkipWhenUnavailable();
        await using var behindProxy = server.App.WithWebHostBuilder(builder =>
            builder.UseSetting("Connection:PublicAddress", "https://suwstocks.example.com")
        );
        using var client = behindProxy.CreateClient();

        var connection = await ReadAsync(client);

        Assert.Equal(("https://suwstocks.example.com/mcp", "deployed"), connection);
    }

    private static async Task<(string? McpAddress, string? Installation)> ReadAsync(HttpClient client)
    {
        var connection = await client.GetFromJsonAsync<JsonElement>("/api/connection", Cancellation);
        return (connection.GetProperty("mcpAddress").GetString(), connection.GetProperty("installation").GetString());
    }
}
