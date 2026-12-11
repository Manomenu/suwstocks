using System.Text.Json;

namespace Suwstocks.Twins.Tests.AlphaVantage;

internal static class AlphaVantageWire
{
    public static async Task<JsonElement> TranscriptAsync(AlphaVantageTarget target, string ticker, string quarter, string? key)
    {
        var cancellation = TestContext.Current.CancellationToken;
        var query = $"query?function=EARNINGS_CALL_TRANSCRIPT&symbol={ticker}&quarter={quarter}";
        using var http = new HttpClient();
        var text = await http.GetStringAsync(new Uri(target.BaseAddress, key is null ? query : $"{query}&apikey={key}"), cancellation);
        using var document = JsonDocument.Parse(text);
        return document.RootElement.Clone();
    }
}
