using Microsoft.Extensions.Caching.Memory;

namespace Suwstocks.Server.Research;

internal sealed class ListedCompanies(SecClient sec, IMemoryCache cache, TimeProvider clock)
{
    private const int MostOffered = 8;

    private static readonly TimeSpan Kept = TimeSpan.FromDays(1);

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

    private async Task<IReadOnlyList<Searchable>> AllAsync(CancellationToken cancellationToken)
    {
        if (cache.TryGetValue(Key, out IReadOnlyList<Searchable>? kept) && kept is not null)
        {
            return kept;
        }
        return (await sec.ListCompaniesAsync(cancellationToken)).Match(
            rows =>
            {
                IReadOnlyList<Searchable> all =
                [
                    .. rows.DistinctBy(row => row.Ticker, StringComparer.OrdinalIgnoreCase)
                        .Select(row => new Searchable(
                            new ListedCompany(row.Ticker.ToUpperInvariant(), row.Title),
                            Plain(row.Ticker),
                            Plain(row.Title)
                        )),
                ];
                cache.Set(Key, all, clock.GetUtcNow() + Kept);
                return all;
            },
            _ => []
        );
    }

    private static int? Rank(string letters, Searchable company) =>
        company.Ticker == letters ? 0
        : company.Ticker.StartsWith(letters, StringComparison.Ordinal) ? 1
        : company.Name.StartsWith(letters, StringComparison.Ordinal) ? 2
        : company.Ticker.Contains(letters, StringComparison.Ordinal) || company.Name.Contains(letters, StringComparison.Ordinal) ? 3
        : null;

    private static string Plain(string text) => string.Concat(text.Where(char.IsLetterOrDigit)).ToLowerInvariant();

    private sealed record Searchable(ListedCompany Listed, string Ticker, string Name);
}
