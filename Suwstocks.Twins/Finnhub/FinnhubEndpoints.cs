using System.Globalization;

namespace Suwstocks.Twins.Finnhub;

internal static class FinnhubEndpoints
{
    private const string TokenHeader = "X-Finnhub-Token";

    public static void MapFinnhub(this IEndpointRouteBuilder routes)
    {
        routes.MapGet("/api/v1/company-news", CompanyNews);
        routes.MapGet("/twin/requests", (FinnhubState state) => state.Asked);
    }

    private static IResult CompanyNews(string? symbol, string? from, string? to, string? token, HttpContext context, FinnhubState state)
    {
        var key = context.Request.Headers[TokenHeader].ToString() is { Length: > 0 } header ? header : token ?? "";
        if (key.Trim().Length == 0)
        {
            return Results.Json(new { error = "Please use an API key." }, statusCode: StatusCodes.Status401Unauthorized);
        }
        if (!state.Admit(symbol ?? "", from))
        {
            return Results.Json(
                new { error = "API limit reached. Please try again later. Remaining Limit: 0" },
                statusCode: StatusCodes.Status429TooManyRequests
            );
        }
        if (string.IsNullOrWhiteSpace(symbol) || !Day(from, out var first) || !Day(to, out var last))
        {
            return Results.Json(
                new { error = "Wrong date format. Please use YYYY-MM-DD" },
                statusCode: StatusCodes.Status422UnprocessableEntity
            );
        }
        var today = state.Today;
        return Results.Json(
            SampleNews
                .All.Where(news => string.Equals(news.Symbol, symbol, StringComparison.OrdinalIgnoreCase))
                .Select(news => (News: news, Day: today.AddDays(-news.DaysAgo)))
                .Where(one => one.Day >= first && one.Day <= last)
                .OrderBy(one => one.News.DaysAgo)
                .Select(
                    (one, index) =>
                        new
                        {
                            category = "company",
                            datetime = new DateTimeOffset(one.Day.ToDateTime(new TimeOnly(13, 30)), TimeSpan.Zero).ToUnixTimeSeconds(),
                            headline = one.News.Headline,
                            id = 1000 + index,
                            image = "",
                            related = one.News.Symbol,
                            source = one.News.Source,
                            summary = one.News.Summary,
                            url = $"https://news.example/{one.News.Symbol.ToLowerInvariant()}/{one.Day:yyyy-MM-dd}-{index}",
                        }
                )
        );
    }

    private static bool Day(string? text, out DateOnly day) =>
        DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out day);
}
