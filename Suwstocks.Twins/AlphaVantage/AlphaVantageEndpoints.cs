namespace Suwstocks.Twins.AlphaVantage;

internal static class AlphaVantageEndpoints
{
    private const string Transcripts = "EARNINGS_CALL_TRANSCRIPT";

    private const string Estimates = "EARNINGS_ESTIMATES";

    public static void MapAlphaVantage(this IEndpointRouteBuilder routes)
    {
        routes.MapGet("/query", Query);
        routes.MapPost("/twin/estimates", (TwinEstimates estimates, AlphaVantageState state) =>
        {
            state.Seed(estimates);
            return Results.NoContent();
        });
        routes.MapGet("/twin/requests", (AlphaVantageState state) => state.Asked);
    }

    private static IResult Query(string? function, string? symbol, string? quarter, string? apikey, AlphaVantageState state)
    {
        if (string.IsNullOrWhiteSpace(apikey))
        {
            return Message(
                "Error Message",
                "the parameter apikey is invalid or missing. Please claim your free API key on (https://www.alphavantage.co/support/#api-key). It should take less than 20 seconds."
            );
        }
        var known = function switch
        {
            Transcripts => !string.IsNullOrWhiteSpace(symbol) && !string.IsNullOrWhiteSpace(quarter),
            Estimates => !string.IsNullOrWhiteSpace(symbol),
            _ => false,
        };
        if (!known || symbol is null)
        {
            return Message(
                "Error Message",
                "Invalid API call. Please retry or visit the documentation (https://www.alphavantage.co/documentation/)."
            );
        }
        if (!state.Admit(apikey, symbol, function == Transcripts ? quarter : null))
        {
            return Message(
                "Information",
                "We have detected your API key as "
                    + apikey
                    + " and our standard API rate limit is 25 requests per day. Please subscribe to any of the premium plans at https://www.alphavantage.co/premium/ to instantly remove all daily rate limits."
            );
        }
        return function == Transcripts ? Transcript(symbol, quarter ?? "") : EstimatesOf(symbol, state);
    }

    private static IResult Message(string name, string text) => Results.Json(new Dictionary<string, string> { [name] = text });

    private static IResult EstimatesOf(string symbol, AlphaVantageState state) =>
        state.Estimates(symbol) is { } estimates
            ? Results.Json(new { symbol = symbol.ToUpperInvariant(), estimates })
            : Results.Json(new { });

    private static IResult Transcript(string symbol, string quarter)
    {
        var found = SampleTranscripts.All.FirstOrDefault(transcript =>
            string.Equals(transcript.Symbol, symbol, StringComparison.OrdinalIgnoreCase) && transcript.Quarter == quarter
        );
        return Results.Json(
            new
            {
                symbol = symbol.ToUpperInvariant(),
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
}
