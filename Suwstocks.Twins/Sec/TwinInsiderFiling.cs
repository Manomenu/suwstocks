namespace Suwstocks.Twins.Sec;

internal sealed record TwinInsiderFiling(
    long Cik,
    string Accession,
    DateOnly FiledOn,
    string Insider,
    bool IsDirector,
    string? OfficerTitle,
    bool Planned,
    IReadOnlyList<TwinInsiderTransaction> Transactions
)
{
    public string Folder => Accession.Replace("-", "", StringComparison.Ordinal);
}
