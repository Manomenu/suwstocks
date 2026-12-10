using System.Text.Json;

namespace Suwstocks.Twins.Sec;

internal sealed record TwinCompany(string Ticker, string Title, IReadOnlyList<TwinFiling> Filings, JsonElement Facts);
