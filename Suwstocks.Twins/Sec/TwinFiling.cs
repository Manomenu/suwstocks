namespace Suwstocks.Twins.Sec;

internal sealed record TwinFiling(string AccessionNumber, string Form, DateOnly FilingDate, DateOnly? ReportDate);
