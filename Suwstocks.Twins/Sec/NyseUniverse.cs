using System.IO.Compression;
using System.Text.Json;

namespace Suwstocks.Twins.Sec;

internal static class NyseUniverse
{
    public const int Companies = 120;

    public const int FirstCik = 9_500_001;

    public const int WithoutFactsCik = FirstCik + Companies;

    private const int Years = 5;

    private const decimal StartShares = 100_000_000m;

    public static decimal GrowthPercent(int index) => index - 20;

    public static IEnumerable<(int Cik, string Ticker, string Name)> Members() =>
        Enumerable.Range(0, Companies + 1).Select(index => (FirstCik + index, $"NY{index:D3}", $"Twin NYSE Company {index}"));

    public static byte[] Archive(DateOnly today)
    {
        using var zipped = new MemoryStream();
        using (var archive = new ZipArchive(zipped, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (cik, _, name) in Members())
            {
                var entry = archive.CreateEntry($"CIK{cik:D10}.json", CompressionLevel.Fastest);
                using var file = entry.Open();
                if (cik == WithoutFactsCik)
                {
                    file.Write("{}"u8);
                    continue;
                }
                JsonSerializer.Serialize(file, Facts(cik, name, cik - FirstCik, today.Year - 1));
            }
        }
        return zipped.ToArray();
    }

    private static object Facts(int cik, string name, int index, int lastYear)
    {
        var growth = 1 + (GrowthPercent(index) / 100m);
        var filings = new[] { lastYear, lastYear - 2, lastYear - 4 };
        var facts = filings.SelectMany(fiscal =>
            Enumerable
                .Range(0, 3)
                .Select(back => fiscal - back)
                .Select(year => new
                {
                    start = $"{year}-01-01",
                    end = $"{year}-12-31",
                    val = SharesIn(growth, year - (lastYear - Years)),
                    accn = $"{cik:D10}-{(fiscal + 1) % 100:D2}-000001",
                    fy = fiscal,
                    fp = "FY",
                    form = "10-K",
                    filed = $"{fiscal + 1}-02-20",
                })
        );
        return new
        {
            cik,
            entityName = name,
            facts = new Dictionary<string, object>
            {
                ["us-gaap"] = new Dictionary<string, object>
                {
                    ["WeightedAverageNumberOfDilutedSharesOutstanding"] = new
                    {
                        label = "Weighted Average Number of Shares Outstanding, Diluted",
                        units = new Dictionary<string, object> { ["shares"] = facts },
                    },
                },
            },
        };
    }

    private static decimal SharesIn(decimal growth, int yearsIn) =>
        Math.Round(StartShares * (decimal)Math.Pow((double)growth, yearsIn / (double)Years), 0);
}
