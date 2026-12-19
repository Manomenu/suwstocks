namespace Suwstocks.Twins.AlphaVantage;

internal sealed record TwinEstimate(
    string Date,
    string Horizon,
    decimal RevenueAverage,
    decimal RevenueLow,
    decimal RevenueHigh,
    int RevenueAnalysts,
    decimal EpsAverage,
    decimal EpsLow,
    decimal EpsHigh,
    int EpsAnalysts,
    decimal EpsAverage90DaysAgo,
    int? EpsUpLast30Days,
    int? EpsDownLast30Days
);
