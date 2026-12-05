using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace Suwstocks.Twins.Tests.Slack;

internal static class SlackWire
{
    public static async Task<SlackReply> PostMessageAsync(SlackTarget target, string? token, string channel, string text)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(target.BaseAddress, "chat.postMessage"))
        {
            Content = JsonContent.Create(new { channel, text }),
        };
        return await SendAsync(request, token);
    }

    public static async Task<SlackReply> HistoryAsync(SlackTarget target, string? token, string channel)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            new Uri(target.BaseAddress, $"conversations.history?channel={Uri.EscapeDataString(channel)}")
        );
        return await SendAsync(request, token);
    }

    public static async Task<SlackReply> SendAsync(HttpRequestMessage request, string? token)
    {
        var cancellation = TestContext.Current.CancellationToken;
        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }
        using var http = new HttpClient();
        using var response = await http.SendAsync(request, cancellation);
        var text = await response.Content.ReadAsStringAsync(cancellation);
        using var document = JsonDocument.Parse(text.Length > 0 ? text : "{}");
        return new SlackReply(response.StatusCode, document.RootElement.Clone());
    }
}
