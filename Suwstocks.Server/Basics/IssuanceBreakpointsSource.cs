using System.Globalization;
using System.IO.Compression;
using System.Text.Json;
using System.Text.RegularExpressions;
using Suwstocks.Ontology.Basics;
using Suwstocks.Server.Research;

namespace Suwstocks.Server.Basics;

internal sealed partial class IssuanceBreakpointsSource(
    IServiceScopeFactory scopes,
    BasicsStore store,
    TimeProvider clock,
    ILogger<IssuanceBreakpointsSource> logger
) : IDisposable
{
    public const int FreshDays = 365;

    public const int FewestCompanies = 100;

    private const int ReportingYears = 2;

    private readonly SemaphoreSlim computing = new(1, 1);
    private IssuanceBreakpoints? current;

    public IssuanceBreakpoints? Current => Volatile.Read(ref current);

    public void Dispose() => computing.Dispose();

    public static IssuanceBreakpoints? Of(IReadOnlyCollection<decimal> growths, DateOnly computedOn)
    {
        if (growths.Count < FewestCompanies)
        {
            return null;
        }
        var sorted = growths.Order().ToList();
        return new IssuanceBreakpoints(
            computedOn,
            sorted.Count,
            [.. Enumerable.Range(0, IssuanceBreakpoints.Top + 1).Select(step => sorted[(int)Math.Round(step / 100.0 * (sorted.Count - 1))])]
        );
    }

    public async Task LoadAsync(CancellationToken cancellationToken) =>
        Volatile.Write(ref current, await store.BreakpointsAsync(cancellationToken));

    public async Task<bool> EnsureAsync(CancellationToken cancellationToken)
    {
        if (!await computing.WaitAsync(0, cancellationToken))
        {
            return false;
        }
        try
        {
            var today = Today;
            if (Current is { } known && today.DayNumber - known.ComputedOn.DayNumber < FreshDays)
            {
                return false;
            }
            if (await ComputeAsync(today, cancellationToken) is not { } computed)
            {
                return false;
            }
            Volatile.Write(ref current, computed);
            LogComputed(computed.Companies);
            return true;
        }
        finally
        {
            computing.Release();
        }
    }

    private DateOnly Today => DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);

    private async Task<IssuanceBreakpoints?> ComputeAsync(DateOnly today, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var sec = scope.ServiceProvider.GetRequiredService<SecClient>();
        var nyse = (await sec.NyseCompaniesAsync(cancellationToken)).Match<IReadOnlySet<int>?>(found => found, _ => null);
        if (nyse is null)
        {
            LogNoList();
            return null;
        }
        var path = Path.Combine(Path.GetTempPath(), $"suwstocks-companyfacts-{Guid.NewGuid():N}.zip");
        try
        {
            if (await sec.SaveFactsArchiveAsync(path, cancellationToken) is { } failure)
            {
                LogNoArchive(failure.ToString());
                return null;
            }
            var growths = await GrowthsAsync(path, nyse, today.AddYears(-ReportingYears), cancellationToken);
            var computed = Of(growths, today);
            if (computed is null)
            {
                LogTooFew(growths.Count);
            }
            return computed;
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static async Task<List<decimal>> GrowthsAsync(
        string path,
        IReadOnlySet<int> nyse,
        DateOnly reportedSince,
        CancellationToken cancellationToken
    )
    {
        List<decimal> growths = [];
        await using var archive = await ZipFile.OpenReadAsync(path, cancellationToken);
        foreach (var entry in archive.Entries)
        {
            var name = FactsFile().Match(entry.Name);
            if (!name.Success || !nyse.Contains(int.Parse(name.Groups["cik"].Value, CultureInfo.InvariantCulture)))
            {
                continue;
            }
            try
            {
                await using var json = await entry.OpenAsync(cancellationToken);
                var facts = await JsonSerializer.DeserializeAsync<SecCompanyFacts>(json, JsonSerializerOptions.Web, cancellationToken);
                if (facts is not null && ShareGrowth.Of(CompanyFigures.Diluted(facts)) is { } growth && growth.To >= reportedSince)
                {
                    growths.Add(growth.Percent);
                }
            }
            catch (JsonException) { }
        }
        return growths;
    }

    [GeneratedRegex(@"^CIK(?<cik>\d{10})\.json$")]
    private static partial Regex FactsFile();

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "The NYSE breakpoints of five-year share growth are computed from {Count} companies"
    )]
    private partial void LogComputed(int count);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "The SEC's list of companies by exchange could not be read; the share issuance flag waits"
    )]
    private partial void LogNoList();

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "The SEC's archive of company facts could not be read ({Failure}); the share issuance flag waits"
    )]
    private partial void LogNoArchive(string failure);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Only {Count} NYSE companies had five years of diluted shares; the share issuance flag waits"
    )]
    private partial void LogTooFew(int count);
}
