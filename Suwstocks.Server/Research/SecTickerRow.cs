using System.Text.Json.Serialization;

namespace Suwstocks.Server.Research;

internal sealed record SecTickerRow([property: JsonPropertyName("cik_str")] int Cik, string Ticker, string Title);
