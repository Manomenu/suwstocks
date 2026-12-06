using System.Net;

namespace Suwstocks.Twins.Tests.Logos;

public abstract class LogoConformance
{
    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    internal abstract LogoTarget Target { get; }

    private static async Task<(HttpStatusCode Status, string? Type, byte[] Body)> GetAsync(LogoTarget target, string ticker)
    {
        var cancellation = TestContext.Current.CancellationToken;
        using var http = new HttpClient();
        using var response = await http.GetAsync(new Uri(target.BaseAddress, $"ticker/{ticker}.png"), cancellation);
        return (
            response.StatusCode,
            response.Content.Headers.ContentType?.MediaType,
            await response.Content.ReadAsByteArrayAsync(cancellation)
        );
    }

    [Fact]
    public async Task The_logo_of_a_known_ticker_is_a_png()
    {
        var (status, type, body) = await GetAsync(Target, Target.Ticker);

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("image/png", type);
        Assert.Equal(PngSignature, body.Take(PngSignature.Length));
    }

    [Fact]
    public async Task An_unknown_ticker_is_404()
    {
        var (status, _, _) = await GetAsync(Target, "NOSUCHTICKERQX");

        Assert.Equal(HttpStatusCode.NotFound, status);
    }
}
