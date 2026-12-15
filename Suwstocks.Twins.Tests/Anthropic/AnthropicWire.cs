using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Suwstocks.Twins.Tests.Anthropic;

internal static class AnthropicWire
{
    public const string Version = "2023-06-01";

    public static object Tool(string name) =>
        new
        {
            name,
            description = "Finds the ticker of a company by its name",
            input_schema = new
            {
                type = "object",
                properties = new { ticker = new { type = "string" } },
                required = new[] { "ticker" },
            },
        };

    public static async Task<(HttpStatusCode Status, JsonElement Body)> CreateAsync(
        AnthropicTarget target,
        string? key,
        object body,
        IReadOnlyList<string>? betas = null
    )
    {
        var cancellation = TestContext.Current.CancellationToken;
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(target.BaseAddress, "v1/messages"))
        {
            Content = JsonContent.Create(body),
        };
        request.Headers.Add("anthropic-version", Version);
        if (betas is [_, ..])
        {
            request.Headers.Add("anthropic-beta", string.Join(',', betas));
        }
        if (key is not null)
        {
            request.Headers.Add("x-api-key", key);
        }
        using var http = new HttpClient();
        using var response = await http.SendAsync(request, cancellation);
        var text = await response.Content.ReadAsStringAsync(cancellation);
        using var document = JsonDocument.Parse(text.Length > 0 ? text : "{}");
        return (response.StatusCode, document.RootElement.Clone());
    }
}
