using System.Globalization;
using System.IO.Compression;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace Suwstocks.Server.Basics;

internal sealed partial class FrenchClient(
    HttpClient http,
    IOptions<FrenchOptions> options,
    IMemoryCache cache,
    ILogger<FrenchClient> logger
)
{
    public const string Archive = "ME_Breakpoints_CSV.zip";

    private const int MicrocapPercentile = 20;

    private const int PercentileStep = 5;

    private const decimal Millions = 1_000_000m;

    private static readonly TimeSpan Kept = TimeSpan.FromHours(12);

    public async Task<MicrocapLine?> MicrocapLineAsync(CancellationToken cancellationToken) =>
        await cache.GetOrCreateAsync(nameof(MicrocapLine), async entry =>
        {
            var line = await ReadAsync(cancellationToken);
            entry.AbsoluteExpirationRelativeToNow = line is null ? TimeSpan.FromMinutes(1) : Kept;
            return line;
        });

    public static MicrocapLine? Parse(string csv) =>
        csv.Split('\n')
            .Select(line => Row().Match(line))
            .Where(match => match.Success)
            .Select(match => match.Groups["values"].Value.Split(',', StringSplitOptions.TrimEntries))
            .Select(values => (Month: values[0], Line: values.ElementAtOrDefault(1 + (MicrocapPercentile / PercentileStep))))
            .Where(row => row.Line is not null)
            .Select(row => new MicrocapLine(
                DateOnly.ParseExact(row.Month + "01", "yyyyMMdd", CultureInfo.InvariantCulture),
                decimal.Parse(row.Line ?? "", CultureInfo.InvariantCulture) * Millions
            ))
            .MaxBy(line => line.Month);

    private async Task<MicrocapLine?> ReadAsync(CancellationToken cancellationToken)
    {
        var address = new Uri(new Uri(options.Value.BaseUrl), Archive);
        try
        {
            using var response = await http.GetAsync(address, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                LogFrenchStatus((int)response.StatusCode, address.AbsolutePath);
                return null;
            }
            await using var zipped = await response.Content.ReadAsStreamAsync(cancellationToken);
            await using var archive = new ZipArchive(zipped, ZipArchiveMode.Read);
            if (archive.Entries.FirstOrDefault(entry => entry.Name.EndsWith(".csv", StringComparison.OrdinalIgnoreCase)) is not { } file)
            {
                LogFrenchUnreadable(address.AbsolutePath);
                return null;
            }
            await using var csv = await file.OpenAsync(cancellationToken);
            using var reader = new StreamReader(csv);
            var line = Parse(await reader.ReadToEndAsync(cancellationToken));
            if (line is null)
            {
                LogFrenchUnreadable(address.AbsolutePath);
            }
            return line;
        }
        catch (Exception error)
            when (error is HttpRequestException or InvalidDataException or FormatException or OperationCanceledException
                && !cancellationToken.IsCancellationRequested
            )
        {
            LogFrenchNoAnswer(error.GetType().Name, address.AbsolutePath);
            return null;
        }
    }

    [GeneratedRegex(@"^\s*(?<values>\d{6}\s*,.*)$")]
    private static partial Regex Row();

    [LoggerMessage(Level = LogLevel.Warning, Message = "Kenneth French's data library answered {Path} with HTTP {Status}")]
    private partial void LogFrenchStatus(int status, string path);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Kenneth French's size breakpoints at {Path} have no monthly row")]
    private partial void LogFrenchUnreadable(string path);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Kenneth French's data library did not answer {Path}: {Kind}")]
    private partial void LogFrenchNoAnswer(string kind, string path);
}
