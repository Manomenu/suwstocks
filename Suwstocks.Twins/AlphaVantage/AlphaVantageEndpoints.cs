namespace Suwstocks.Twins.AlphaVantage;

internal static class AlphaVantageEndpoints
{
    private const string NoKey =
        "the parameter apikey is invalid or missing. Please claim your free API key on (https://www.alphavantage.co/support/#api-key). It should take less than 20 seconds.";

    private const string InvalidCall =
        "Invalid API call. Please retry or visit the documentation (https://www.alphavantage.co/documentation/) for EARNINGS_ESTIMATES.";

    public static void MapAlphaVantage(this IEndpointRouteBuilder routes)
    {
        routes.MapGet("/query", Query);
        routes.MapPost("/twin/estimates", (TwinEstimates estimates, AlphaVantageState state) =>
        {
            state.Seed(estimates);
            return Results.NoContent();
        });
        routes.MapGet("/twin/requests", (AlphaVantageState state) => Results.Json(state.Asked));
    }

    private static IResult Query(string? function, string? symbol, string? apikey, AlphaVantageState state)
    {
        if (string.IsNullOrWhiteSpace(apikey))
        {
            return Results.Json(new Dictionary<string, string> { ["Error Message"] = NoKey });
        }
        if (function != "EARNINGS_ESTIMATES" || string.IsNullOrWhiteSpace(symbol))
        {
            return Results.Json(new Dictionary<string, string> { ["Error Message"] = InvalidCall });
        }
        return state.Estimates(symbol) is { } estimates
            ? Results.Json(new { symbol = symbol.ToUpperInvariant(), estimates })
            : Results.Json(new { });
    }
}
