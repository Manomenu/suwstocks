namespace Suwstocks.Twins.Tiingo;

internal static class TiingoEndpoints
{
    private const string TokenPrefix = "Token ";

    public static void MapTiingo(this IEndpointRouteBuilder routes)
    {
        routes.MapGet("/tiingo/daily/{ticker}/prices", Prices);
        routes.MapPost("/twin/prices", (TwinPrices prices, TiingoState state) =>
        {
            state.Seed(prices);
            return Results.NoContent();
        });
        routes.MapDelete("/twin/prices", (TiingoState state) =>
        {
            state.Forget();
            return Results.NoContent();
        });
    }

    private static IResult Prices(string ticker, DateOnly? startDate, DateOnly? endDate, HttpContext context, TiingoState state)
    {
        var header = context.Request.Headers.Authorization.ToString();
        var token = header.StartsWith(TokenPrefix, StringComparison.Ordinal)
            ? header[TokenPrefix.Length..]
            : context.Request.Query["token"].ToString();
        if (token.Trim().Length == 0)
        {
            return Results.Json(new { detail = "Please supply a token" }, statusCode: StatusCodes.Status401Unauthorized);
        }
        var to = endDate ?? DateOnly.MaxValue;
        var closes = state.Closes(ticker, startDate ?? to, to);
        if (closes is null)
        {
            return Results.Json(new { detail = $"Error: Ticker '{ticker}' not found" }, statusCode: StatusCodes.Status404NotFound);
        }
        return Results.Json(
            closes.Select(close => new
            {
                date = $"{close.Date:yyyy-MM-dd}T00:00:00.000Z",
                close = close.AdjClose,
                high = close.AdjClose,
                low = close.AdjClose,
                open = close.AdjClose,
                volume = 1_000_000,
                adjClose = close.AdjClose,
                adjHigh = close.AdjClose,
                adjLow = close.AdjClose,
                adjOpen = close.AdjClose,
                adjVolume = 1_000_000,
                divCash = 0.0m,
                splitFactor = 1.0m,
            })
        );
    }
}
