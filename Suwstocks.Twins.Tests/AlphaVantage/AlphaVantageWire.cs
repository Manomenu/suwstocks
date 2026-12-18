using System.Text.Json;

namespace Suwstocks.Twins.Tests.AlphaVantage;

internal static class AlphaVantageWire
{
    public static Task<JsonElement> TranscriptAsync(AlphaVantageTarget target, string ticker, string quarter, string? key) =>
        AskAsync(target, $"query?function=EARNINGS_CALL_TRANSCRIPT&symbol={ticker}&quarter={quarter}", key);

    public static Task<JsonElement> EstimatesAsync(AlphaVantageTarget target, string ticker, string key) =>
        AskAsync(target, $"query?function=EARNINGS_ESTIMATES&symbol={ticker}", key);

    private static async Task<JsonElement> AskAsync(AlphaVantageTarget target, string query, string? key)
    {
        var cancellation = TestContext.Current.CancellationToken;
        using var http = new HttpClient();
        var text = await http.GetStringAsync(new Uri(target.BaseAddress, key is null ? query : $"{query}&apikey={key}"), cancellation);
        using var document = JsonDocument.Parse(text);
        return document.RootElement.Clone();
    }
}
