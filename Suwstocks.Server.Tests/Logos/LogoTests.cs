using System.Net;

namespace Suwstocks.Server.Tests.Logos;

public sealed class LogoTests(TestDatabase database, ClassServer server) : IClassFixture<ClassServer>
{
    [Fact]
    public async Task A_ticker_with_a_logo_gets_its_png_and_one_without_gets_404()
    {
        database.SkipWhenUnavailable();
        var cancel = TestContext.Current.CancellationToken;
        using var client = server.App.CreateClient();

        using var known = await client.GetAsync(new Uri("/api/logos/HLVD", UriKind.Relative), cancel);
        using var unknown = await client.GetAsync(new Uri("/api/logos/QRNT", UriKind.Relative), cancel);
        using var notATicker = await client.GetAsync(new Uri("/api/logos/NOT-A-TICKER", UriKind.Relative), cancel);

        Assert.Equal(HttpStatusCode.OK, known.StatusCode);
        Assert.Equal("image/png", known.Content.Headers.ContentType?.MediaType);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, notATicker.StatusCode);
    }
}
