using System.Text.Json.Serialization;

namespace Suwstocks.Server.Basics;

internal sealed record AlphaVantageRow(
    [property: JsonPropertyName("date")] string? Date,
    [property: JsonPropertyName("horizon")] string? Horizon,
    [property: JsonPropertyName("eps_estimate_average")] string? Average,
    [property: JsonPropertyName("eps_estimate_average_90_days_ago")] string? AverageNinetyDaysAgo,
    [property: JsonPropertyName("eps_estimate_analyst_count")] string? Analysts
);
