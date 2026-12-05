namespace Suwstocks.Server.Research;

internal sealed record SecRecentFilings(
    IReadOnlyList<string> AccessionNumber,
    IReadOnlyList<DateOnly> FilingDate,
    IReadOnlyList<string> ReportDate,
    IReadOnlyList<string> Form,
    IReadOnlyList<string> PrimaryDocument,
    IReadOnlyList<string> PrimaryDocDescription
);
