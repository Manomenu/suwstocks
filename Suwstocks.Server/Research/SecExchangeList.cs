using System.Text.Json;

namespace Suwstocks.Server.Research;

internal sealed record SecExchangeList(IReadOnlyList<string> Fields, IReadOnlyList<IReadOnlyList<JsonElement>> Data)
{
    private const string Nyse = "NYSE";

    public HashSet<int> NyseCompanies()
    {
        var cik = Fields.ToList().IndexOf("cik");
        var exchange = Fields.ToList().IndexOf("exchange");
        return cik < 0 || exchange < 0
            ? []
            :
            [
                .. Data.Where(row =>
                        row.Count > Math.Max(cik, exchange)
                        && row[exchange].ValueKind == JsonValueKind.String
                        && row[exchange].GetString() == Nyse
                        && row[cik].ValueKind == JsonValueKind.Number
                    )
                    .Select(row => row[cik].GetInt32()),
            ];
    }
}
