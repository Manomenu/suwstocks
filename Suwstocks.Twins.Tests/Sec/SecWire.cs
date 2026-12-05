namespace Suwstocks.Twins.Tests.Sec;

internal static class SecWire
{
    public static async Task<SecReply> GetAsync(Uri address, string? userAgent)
    {
        var cancellation = TestContext.Current.CancellationToken;
        using var request = new HttpRequestMessage(HttpMethod.Get, address);
        if (userAgent is not null)
        {
            request.Headers.TryAddWithoutValidation("User-Agent", userAgent);
        }
        using var http = new HttpClient();
        using var response = await http.SendAsync(request, cancellation);
        return new SecReply(
            response.StatusCode,
            response.Content.Headers.ContentType?.MediaType,
            await response.Content.ReadAsStringAsync(cancellation)
        );
    }

    public static Task<SecReply> TickersAsync(SecTarget target, string? userAgent) =>
        GetAsync(new Uri(target.BaseAddress, "files/company_tickers.json"), userAgent);

    public static Task<SecReply> SubmissionsAsync(SecTarget target, string paddedCik) =>
        GetAsync(new Uri(target.DataAddress, $"submissions/CIK{paddedCik}.json"), target.UserAgent);

    public static Task<SecReply> FactsAsync(SecTarget target, string paddedCik) =>
        GetAsync(new Uri(target.DataAddress, $"api/xbrl/companyfacts/CIK{paddedCik}.json"), target.UserAgent);

    public static Task<SecReply> DocumentAsync(SecTarget target, int cik, string accession, string document) =>
        GetAsync(
            new Uri(target.BaseAddress, $"Archives/edgar/data/{cik}/{accession.Replace("-", "", StringComparison.Ordinal)}/{document}"),
            target.UserAgent
        );
}
