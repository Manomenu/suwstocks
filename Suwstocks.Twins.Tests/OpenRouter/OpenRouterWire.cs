using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace Suwstocks.Twins.Tests.OpenRouter;

internal static class OpenRouterWire
{
    public static object Tool(string name) =>
        new
        {
            type = "function",
            function = new
            {
                name,
                description = "Finds the ticker of a company by its name",
                parameters = new
                {
                    type = "object",
                    properties = new { ticker = new { type = "string" } },
                    required = new[] { "ticker" },
                },
            },
        };

    public static async Task<OpenRouterReply> CompleteAsync(OpenRouterTarget target, string? key, object body)
    {
        var cancellation = TestContext.Current.CancellationToken;
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(target.BaseAddress, "chat/completions"))
        {
            Content = JsonContent.Create(body),
        };
        if (key is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
        }
        using var http = new HttpClient();
        using var response = await http.SendAsync(request, cancellation);
        var text = await response.Content.ReadAsStringAsync(cancellation);
        using var document = JsonDocument.Parse(text.Length > 0 ? text : "{}");
        return new OpenRouterReply(response.StatusCode, document.RootElement.Clone());
    }
}
