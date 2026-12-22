using System.Net.Http.Headers;

namespace Suwstocks.Twins.Tests.Tiingo;

internal static class TiingoWire
{
    public static readonly DateOnly From = new(2025, 10, 1);
    public static readonly DateOnly To = new(2025, 10, 31);

    public static async Task<TiingoReply> PricesAsync(TiingoTarget target, string ticker, string? token)
    {
        var cancellation = TestContext.Current.CancellationToken;
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            new Uri(target.BaseAddress, $"tiingo/daily/{ticker}/prices?startDate={From:yyyy-MM-dd}&endDate={To:yyyy-MM-dd}")
        );
        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Token", token);
        }
        using var http = new HttpClient();
        using var response = await http.SendAsync(request, cancellation);
        return new TiingoReply(response.StatusCode, await response.Content.ReadAsStringAsync(cancellation));
    }
}
