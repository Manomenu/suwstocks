using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Suwstocks.Twins.Sec;

internal sealed class SecSeeds(TimeProvider clock)
{
    public const int FirstCik = 9_100_001;

    private const string TickersFile = "www/files/company_tickers.json";

    private const string ExchangeFile = "www/files/company_tickers_exchange.json";

    private const string ArchiveFile = "www/Archives/edgar/daily-index/xbrl/companyfacts.zip";

    private readonly ConcurrentDictionary<string, (int Cik, TwinCompany Company)> seeded = new(StringComparer.OrdinalIgnoreCase);
    private readonly Lock gate = new();
    private byte[]? archive;

    public int Seed(TwinCompany company)
    {
        lock (gate)
        {
            var cik = seeded.TryGetValue(company.Ticker, out var known) ? known.Cik : FirstCik + seeded.Count;
            seeded[company.Ticker] = (cik, company);
            return cik;
        }
    }

    public (byte[] Body, string Type)? Serve(string host, string path, Func<string, Stream?> sample)
    {
        var file = $"{host}/{path}";
        if (file == TickersFile)
        {
            return (Tickers(sample(file)), "application/json");
        }
        if (file == ExchangeFile)
        {
            return (Exchanges(sample(TickersFile)), "application/json");
        }
        if (file == ArchiveFile)
        {
            lock (gate)
            {
                archive ??= NyseUniverse.Archive(DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime));
                return (archive, "application/zip");
            }
        }
        foreach (var (cik, company) in seeded.Values)
        {
            if (file == $"data/submissions/CIK{cik:D10}.json")
            {
                return (Submissions(cik, company), "application/json");
            }
            if (file == $"data/api/xbrl/companyfacts/CIK{cik:D10}.json")
            {
                return (JsonSerializer.SerializeToUtf8Bytes(company.Facts), "application/json");
            }
        }
        return null;
    }

    private byte[] Tickers(Stream? embedded)
    {
        var rows = (embedded is null ? null : JsonNode.Parse(embedded)?.AsObject()) ?? [];
        var next = rows.Select(row => int.Parse(row.Key, CultureInfo.InvariantCulture)).DefaultIfEmpty(-1).Max() + 1;
        foreach (var (cik, company) in seeded.Values)
        {
            rows[next++.ToString(CultureInfo.InvariantCulture)] = new JsonObject
            {
                ["cik_str"] = cik,
                ["ticker"] = company.Ticker,
                ["title"] = company.Title,
            };
        }
        return JsonSerializer.SerializeToUtf8Bytes(rows);
    }

    private byte[] Exchanges(Stream? embedded)
    {
        var samples = embedded is null ? [] : (JsonNode.Parse(embedded)?.AsObject() ?? []).Select(row => row.Value).OfType<JsonNode>();
        var data = new JsonArray();
        foreach (var row in samples)
        {
            data.Add(new JsonArray((int?)row["cik_str"], (string?)row["title"], (string?)row["ticker"], "Nasdaq"));
        }
        foreach (var (cik, ticker, name) in NyseUniverse.Members())
        {
            data.Add(new JsonArray(cik, name, ticker, "NYSE"));
        }
        foreach (var (cik, company) in seeded.Values)
        {
            data.Add(new JsonArray(cik, company.Title, company.Ticker, "NYSE"));
        }
        return JsonSerializer.SerializeToUtf8Bytes(
            new JsonObject { ["fields"] = new JsonArray("cik", "name", "ticker", "exchange"), ["data"] = data }
        );
    }

    private static byte[] Submissions(int cik, TwinCompany company)
    {
        var filings = company.Filings.OrderByDescending(filing => filing.FilingDate).ToList();
        return JsonSerializer.SerializeToUtf8Bytes(
            new
            {
                cik = cik.ToString(CultureInfo.InvariantCulture),
                name = company.Title,
                tickers = new[] { company.Ticker },
                filings = new
                {
                    recent = new
                    {
                        accessionNumber = filings.Select(filing => filing.AccessionNumber),
                        filingDate = filings.Select(filing => filing.FilingDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
                        reportDate = filings.Select(filing =>
                            filing.ReportDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? ""
                        ),
                        form = filings.Select(filing => filing.Form),
                        primaryDocument = filings.Select(filing => $"{filing.Form.ToLowerInvariant()}.htm"),
                        primaryDocDescription = filings.Select(filing => filing.Form),
                    },
                },
            }
        );
    }
}
