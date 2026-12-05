using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;
using Suwstocks.Server.Api;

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

    [Theory]
    [InlineData("suwstocks.example.com")]
    [InlineData("ftp://suwstocks.example.com")]
    [InlineData("https://owner:secret@suwstocks.example.com")]
    public void A_public_address_that_is_not_an_http_address_without_user_info_stops_the_server_at_start(string address)
    {
        database.SkipWhenUnavailable();
        using var refused = server.App.WithWebHostBuilder(builder => builder.UseSetting("Connection:PublicAddress", address));

        var failure = Assert.Throws<OptionsValidationException>(refused.CreateClient);

        Assert.Contains(ConnectionOptions.Invalid, failure.Message);
    }

    [Fact]
    public async Task A_request_with_a_host_that_is_no_address_is_a_bad_request()
    {
        using var client = server.App.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/connection");
        request.Headers.TryAddWithoutValidation("Host", "not a host");

        using var response = await client.SendAsync(request, Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private static async Task<(string? McpAddress, string? Installation)> ReadAsync(HttpClient client)
    {
        var connection = await client.GetFromJsonAsync<JsonElement>("/api/connection", Cancellation);
        return (connection.GetProperty("mcpAddress").GetString(), connection.GetProperty("installation").GetString());
    }
}
