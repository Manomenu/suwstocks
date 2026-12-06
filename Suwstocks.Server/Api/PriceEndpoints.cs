using Suwstocks.Ontology.Companies;
using Suwstocks.Server.Mcp;
using Suwstocks.Server.Research;

namespace Suwstocks.Server.Api;

internal static class PriceEndpoints
{
    public static readonly IReadOnlyList<ReadTool> Reads =
    [
        new(
            "company-prices",
            "/api/companies/{ticker}/prices",
            "Reads a company's daily closing prices of the last twelve months, adjusted for splits and dividends, oldest first: what the chart of the company draws. Empty when the prices cannot be read now or the ticker is not a US ticker.",
            YearAsync
        ),
    ];

    public static void MapPrices(this IEndpointRouteBuilder routes) => routes.MapGroup("/companies/{ticker}").MapGet("/prices", YearAsync);

    private static async Task<IReadOnlyList<DailyClose>> YearAsync(
        string ticker,
        TiingoClient prices,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        if (Ticker.Parse(ticker) is not { } known)
        {
            return [];
        }
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var reply = await prices.DailyAsync(known.Value, today.AddYears(-1), today, cancellationToken);
        return reply.Match(closes => closes, _ => []);
    }
}
