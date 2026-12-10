using System.Net.Http.Json;

namespace Suwstocks.Twins.Tests.Parallel;

internal static class ParallelWire
{
    public static object Search(string query, int results) =>
        new
        {
            search_queries = new[] { query },
            mode = "fast",
            max_chars_total = 4000,
            advanced_settings = new { max_results = results },
        };

    public static async Task<ParallelReply> SearchAsync(ParallelTarget target, string? key, object body)
    {
        var cancellation = TestContext.Current.CancellationToken;
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(target.BaseAddress, "v1/search"))
        {
            Content = JsonContent.Create(body),
        };
        if (key is not null)
        {
            request.Headers.Add("x-api-key", key);
        }
        using var http = new HttpClient();
        using var response = await http.SendAsync(request, cancellation);
        return new ParallelReply(response.StatusCode, await response.Content.ReadAsStringAsync(cancellation));
    }
}
