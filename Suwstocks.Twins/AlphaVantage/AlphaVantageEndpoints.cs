namespace Suwstocks.Twins.AlphaVantage;

internal static class AlphaVantageEndpoints
{
    private const string Transcripts = "EARNINGS_CALL_TRANSCRIPT";
    private const string Estimates = "EARNINGS_ESTIMATES";

    public static void MapAlphaVantage(this IEndpointRouteBuilder routes)
    {
        routes.MapGet("/query", Query);
        routes.MapGet("/twin/requests", (AlphaVantageState state) => state.Asked);
    }

    private static IResult Query(string? function, string? symbol, string? quarter, string? apikey, AlphaVantageState state)
    {
        if (string.IsNullOrWhiteSpace(apikey))
        {
            return Results.Json(
                new Dictionary<string, string>
                {
                    ["Error Message"] =
                        "the parameter apikey is invalid or missing. Please claim your free API key on (https://www.alphavantage.co/support/#api-key). It should take less than 20 seconds.",
                }
            );
        }
        var asksEstimates = function == Estimates && !string.IsNullOrWhiteSpace(symbol);
        if (!asksEstimates && (function != Transcripts || string.IsNullOrWhiteSpace(symbol) || string.IsNullOrWhiteSpace(quarter)))
        {
            return Results.Json(
                new Dictionary<string, string>
                {
                    ["Error Message"] =
                        "Invalid API call. Please retry or visit the documentation (https://www.alphavantage.co/documentation/).",
                }
            );
        }
        if (!state.Admit(apikey, symbol ?? "", asksEstimates ? null : quarter))
        {
            return Results.Json(
                new Dictionary<string, string>
                {
                    ["Information"] =
                        "We have detected your API key as "
                        + apikey
                        + " and our standard API rate limit is 25 requests per day. Please subscribe to any of the premium plans at https://www.alphavantage.co/premium/ to instantly remove all daily rate limits.",
                }
            );
        }
        if (asksEstimates)
        {
            return EstimatesOf(symbol ?? "");
        }
        var found = SampleTranscripts.All.FirstOrDefault(transcript =>
            string.Equals(transcript.Symbol, symbol, StringComparison.OrdinalIgnoreCase) && transcript.Quarter == quarter
        );
        return Results.Json(
            new
            {
                symbol = symbol?.ToUpperInvariant(),
                quarter,
                transcript = (found?.Statements ?? []).Select(statement => new
                {
                    speaker = statement.Speaker,
                    title = statement.Title,
                    content = statement.Content,
                    sentiment = statement.Sentiment,
                }),
            }
        );
    }

    private static IResult EstimatesOf(string symbol) =>
        SampleEstimates.All.TryGetValue(symbol, out var estimates)
            ? Results.Json(
                new
                {
                    symbol = symbol.ToUpperInvariant(),
                    estimates = estimates.Select(estimate => new Dictionary<string, string?>
                    {
                        ["date"] = estimate.Date,
                        ["horizon"] = estimate.Horizon,
                        ["eps_estimate_average"] = Number(estimate.EpsAverage),
                        ["eps_estimate_high"] = Number(estimate.EpsHigh),
                        ["eps_estimate_low"] = Number(estimate.EpsLow),
                        ["eps_estimate_analyst_count"] = Number(estimate.EpsAnalysts),
                        ["eps_estimate_average_7_days_ago"] = Number(estimate.EpsAverage),
                        ["eps_estimate_average_30_days_ago"] = Number(estimate.EpsAverage),
                        ["eps_estimate_average_60_days_ago"] = Number(estimate.EpsAverage90DaysAgo),
                        ["eps_estimate_average_90_days_ago"] = Number(estimate.EpsAverage90DaysAgo),
                        ["eps_estimate_revision_up_trailing_7_days"] = null,
                        ["eps_estimate_revision_down_trailing_7_days"] = null,
                        ["eps_estimate_revision_up_trailing_30_days"] = estimate.EpsUpLast30Days is { } up ? Number(up) : null,
                        ["eps_estimate_revision_down_trailing_30_days"] = estimate.EpsDownLast30Days is { } down ? Number(down) : null,
                        ["revenue_estimate_average"] = Number(estimate.RevenueAverage),
                        ["revenue_estimate_high"] = Number(estimate.RevenueHigh),
                        ["revenue_estimate_low"] = Number(estimate.RevenueLow),
                        ["revenue_estimate_analyst_count"] = Number(estimate.RevenueAnalysts),
                    }),
                }
            )
            : Results.Json(new { symbol = symbol.ToUpperInvariant(), estimates = Array.Empty<object>() });

    private static string Number(decimal value) => value.ToString("0.0000", System.Globalization.CultureInfo.InvariantCulture);
}
