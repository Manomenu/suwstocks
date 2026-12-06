using Microsoft.Extensions.Caching.Memory;
using Suwstocks.Ontology.Companies;

namespace Suwstocks.Server.Research;

internal sealed class ListedCompanies(SecClient sec, IMemoryCache cache, TimeProvider clock)
{
    private const int MostOffered = 8;

    private static readonly TimeSpan KeptForADay = TimeSpan.FromDays(1);

    private static readonly TimeSpan KeptAfterFailure = TimeSpan.FromMinutes(5);

    private static readonly SemaphoreSlim Loading = new(1, 1);

    private static readonly object Key = new();

    public async Task<IReadOnlyList<ListedCompany>> SearchAsync(string typed, CancellationToken cancellationToken)
    {
        var letters = Plain(typed);
        if (letters.Length == 0)
        {
            return [];
        }
        return
        [
            .. (await AllAsync(cancellationToken))
                .Select(company => (company, rank: Rank(letters, company)))
                .Where(match => match.rank is not null)
                .OrderBy(match => match.rank)
                .ThenBy(match => match.company.Ticker, StringComparer.Ordinal)
                .Take(MostOffered)
                .Select(match => match.company.Listed),
        ];
    }

    public async Task<ListedName> NameOfAsync(Ticker ticker, CancellationToken cancellationToken)
    {
        var all = await AllAsync(cancellationToken);
        if (all.Count == 0)
        {
            return ListedName.Unreadable;
        }
        return all.FirstOrDefault(company => company.Listed.Ticker == ticker.Value) is { } found
            ? ListedName.Of(found.Listed.Name)
            : ListedName.NotListed;
    }

    private async Task<IReadOnlyList<Searchable>> AllAsync(CancellationToken cancellationToken)
    {
        if (Cached(out var kept))
        {
            return kept;
        }
        await Loading.WaitAsync(cancellationToken);
        try
        {
            if (Cached(out kept))
            {
                return kept;
            }
            var (all, keptFor) = (await sec.ListCompaniesAsync(cancellationToken)).Match(
                rows => (Searchables(rows), KeptForADay),
                _ => ([], KeptAfterFailure)
            );
            cache.Set(Key, all, clock.GetUtcNow() + keptFor);
            return all;
        }
        finally
        {
            Loading.Release();
        }
    }

    private bool Cached(out IReadOnlyList<Searchable> kept)
    {
        kept = cache.TryGetValue(Key, out IReadOnlyList<Searchable>? found) && found is not null ? found : [];
        return found is not null;
    }

    private static IReadOnlyList<Searchable> Searchables(IReadOnlyList<SecTickerRow> rows) =>
        [
            .. rows.DistinctBy(row => row.Ticker, StringComparer.OrdinalIgnoreCase)
                .Select(row => new Searchable(
                    new ListedCompany(row.Ticker.ToUpperInvariant(), row.Title),
                    Plain(row.Ticker),
                    Plain(row.Title)
                )),
        ];

    private static int? Rank(string letters, Searchable company) =>
        company.Ticker == letters ? 0
        : company.Ticker.StartsWith(letters, StringComparison.Ordinal) ? 1
        : company.Name.StartsWith(letters, StringComparison.Ordinal) ? 2
        : company.Ticker.Contains(letters, StringComparison.Ordinal) || company.Name.Contains(letters, StringComparison.Ordinal) ? 3
        : null;

    private static string Plain(string text) => string.Concat(text.Where(char.IsLetterOrDigit)).ToLowerInvariant();

    private sealed record Searchable(ListedCompany Listed, string Ticker, string Name);
}
