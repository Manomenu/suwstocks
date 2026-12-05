namespace Suwstocks.Server.Research;

internal sealed record SecFiling(
    Cik Cik,
    string AccessionNumber,
    string Form,
    DateOnly FilingDate,
    DateOnly? ReportDate,
    string PrimaryDocument,
    string Description
);
