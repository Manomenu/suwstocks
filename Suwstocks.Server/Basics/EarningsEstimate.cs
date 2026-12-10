namespace Suwstocks.Server.Basics;

internal sealed record EarningsEstimate(DateOnly FiscalYearEnd, decimal Average, decimal? AverageNinetyDaysAgo, int Analysts);
