using System.Text.Json.Serialization;

namespace Suwstocks.Server.Research;

internal sealed record AlphaVantageEstimate(
    DateOnly? Date,
    string? Horizon,
    [property: JsonPropertyName("revenue_estimate_average")] decimal? RevenueAverage,
    [property: JsonPropertyName("revenue_estimate_low")] decimal? RevenueLow,
    [property: JsonPropertyName("revenue_estimate_high")] decimal? RevenueHigh,
    [property: JsonPropertyName("revenue_estimate_analyst_count")] decimal? RevenueAnalysts,
    [property: JsonPropertyName("eps_estimate_average")] decimal? EpsAverage,
    [property: JsonPropertyName("eps_estimate_low")] decimal? EpsLow,
    [property: JsonPropertyName("eps_estimate_high")] decimal? EpsHigh,
    [property: JsonPropertyName("eps_estimate_analyst_count")] decimal? EpsAnalysts,
    [property: JsonPropertyName("eps_estimate_average_7_days_ago")] decimal? EpsAverage7DaysAgo,
    [property: JsonPropertyName("eps_estimate_average_30_days_ago")] decimal? EpsAverage30DaysAgo,
    [property: JsonPropertyName("eps_estimate_average_60_days_ago")] decimal? EpsAverage60DaysAgo,
    [property: JsonPropertyName("eps_estimate_average_90_days_ago")] decimal? EpsAverage90DaysAgo,
    [property: JsonPropertyName("eps_estimate_revision_up_trailing_7_days")] decimal? EpsUpLast7Days,
    [property: JsonPropertyName("eps_estimate_revision_down_trailing_7_days")] decimal? EpsDownLast7Days,
    [property: JsonPropertyName("eps_estimate_revision_up_trailing_30_days")] decimal? EpsUpLast30Days,
    [property: JsonPropertyName("eps_estimate_revision_down_trailing_30_days")] decimal? EpsDownLast30Days
);
