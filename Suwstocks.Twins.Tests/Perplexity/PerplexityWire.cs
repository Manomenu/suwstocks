using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace Suwstocks.Twins.Tests.Perplexity;

internal static class PerplexityWire
{
    public static object Search(string query, int results) =>
        new
        {
            query,
            search_type = "fast",
            max_results = results,
            max_tokens_per_page = 400,
        };

    public static async Task<PerplexityReply> SearchAsync(PerplexityTarget target, string? key, object body)
    {
        var cancellation = TestContext.Current.CancellationToken;
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(target.BaseAddress, "search"))
        {
            Content = JsonContent.Create(body),
        };
        if (key is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
        }
        using var http = new HttpClient();
        using var response = await http.SendAsync(request, cancellation);
        return new PerplexityReply(response.StatusCode, await response.Content.ReadAsStringAsync(cancellation));
    }
}
