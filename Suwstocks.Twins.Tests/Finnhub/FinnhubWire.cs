namespace Suwstocks.Twins.Tests.Finnhub;

internal static class FinnhubWire
{
    public static readonly DateOnly From = new(2000, 1, 1);
    public static readonly DateOnly To = new(2100, 1, 1);

    public static async Task<FinnhubReply> NewsAsync(FinnhubTarget target, string ticker, string? token)
    {
        var cancellation = TestContext.Current.CancellationToken;
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            new Uri(target.BaseAddress, $"company-news?symbol={ticker}&from={From:yyyy-MM-dd}&to={To:yyyy-MM-dd}")
        );
        if (token is not null)
        {
            request.Headers.Add("X-Finnhub-Token", token);
        }
        using var http = new HttpClient();
        using var response = await http.SendAsync(request, cancellation);
        return new FinnhubReply(response.StatusCode, await response.Content.ReadAsStringAsync(cancellation));
    }
}
