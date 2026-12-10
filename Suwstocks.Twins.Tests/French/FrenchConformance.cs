using System.Globalization;
using System.IO.Compression;

namespace Suwstocks.Twins.Tests.French;

public abstract class FrenchConformance
{
    private const int PercentileColumns = 20;

    internal abstract FrenchTarget Target { get; }

    [Fact]
    public async Task The_breakpoints_are_one_csv_in_a_zip_with_a_row_a_month_of_twenty_percentiles_in_millions()
    {
        var cancellation = TestContext.Current.CancellationToken;
        using var http = new HttpClient();
        await using var body = await http.GetStreamAsync(new Uri(Target.BaseAddress, "ME_Breakpoints_CSV.zip"), cancellation);
        await using var archive = await ZipArchive.CreateAsync(
            body,
            ZipArchiveMode.Read,
            leaveOpen: false,
            entryNameEncoding: null,
            cancellation
        );
        var entry = Assert.Single(archive.Entries);
        using var reader = new StreamReader(await entry.OpenAsync(cancellation));
        var text = await reader.ReadToEndAsync(cancellation);

        var rows = text.Split('\n')
            .Select(line => line.Split(',', StringSplitOptions.TrimEntries))
            .Where(cells => cells[0].Length == 6 && cells[0].All(char.IsAsciiDigit))
            .ToList();
        var latest = rows[^1];
        var month = DateOnly.ParseExact(latest[0], "yyyyMM", CultureInfo.InvariantCulture);

        Assert.Equal(2 + PercentileColumns, latest.Length);
        Assert.Equal(rows.Select(row => row[0]).Order(StringComparer.Ordinal), rows.Select(row => row[0]));
        Assert.True(month.Year >= 2026, latest[0]);
        Assert.InRange(decimal.Parse(latest[5], CultureInfo.InvariantCulture), 100m, 100_000m);
    }
}
