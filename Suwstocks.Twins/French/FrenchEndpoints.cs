using System.Globalization;
using System.IO.Compression;
using System.Text;

namespace Suwstocks.Twins.French;

internal static class FrenchEndpoints
{
    public const decimal MicrocapLineMillions = 1011.61m;

    private const int Percentiles = 20;

    private const int Months = 3;

    public static void MapFrench(this IEndpointRouteBuilder routes) =>
        routes.MapGet("/ME_Breakpoints_CSV.zip", (TimeProvider clock) => Results.Bytes(Archive(clock), "application/x-zip-compressed"));

    private static byte[] Archive(TimeProvider clock)
    {
        using var zipped = new MemoryStream();
        using (var archive = new ZipArchive(zipped, ZipArchiveMode.Create, leaveOpen: true))
        {
            var entry = archive.CreateEntry("ME_Breakpoints.csv");
            using var writer = new StreamWriter(entry.Open(), Encoding.ASCII);
            writer.Write(Csv(DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime)));
        }
        return zipped.ToArray();
    }

    private static string Csv(DateOnly today)
    {
        var text = new StringBuilder();
        text.Append(
            "This file was created using the twin's database.  It contains every 5th NYSE ME percentile (divided by 1000000).\r\n\r\n"
        );
        for (var back = Months + 1; back >= 2; back--)
        {
            var month = today.AddMonths(-back);
            var values = Enumerable.Range(1, Percentiles).Select(step => step == 4 ? MicrocapLineMillions : step * 300m);
            text.Append(CultureInfo.InvariantCulture, $"{month:yyyyMM},  1165,")
                .AppendJoin(',', values.Select(value => value.ToString("F2", CultureInfo.InvariantCulture).PadLeft(12)))
                .Append("\r\n");
        }
        text.Append("\r\nCopyright 2026 Eugene F. Fama and Kenneth R. French\r\n");
        return text.ToString();
    }
}
