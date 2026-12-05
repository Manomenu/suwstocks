namespace Suwstocks.Server.Research;

internal sealed record ListedFiling(
    string AccessionNumber,
    string Form,
    DateOnly FilingDate,
    DateOnly? ReportDate,
    string Description,
    Uri Url
);
