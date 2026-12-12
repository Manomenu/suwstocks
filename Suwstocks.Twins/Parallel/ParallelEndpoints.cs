using System.Text.Json;

namespace Suwstocks.Twins.Parallel;

internal static class ParallelEndpoints
{
    public const string OutOfCredits = "out-of-credits";

    private const string KeyHeader = "x-api-key";
    private const int DefaultResults = 10;
    private const int MostResults = 10;

    public static void MapParallel(this IEndpointRouteBuilder routes)
    {
        routes.MapPost("/v1/search", SearchAsync);
        routes.MapGet("/twin/searches", (ParallelState state) => state.Searches);
    }

    private static async Task<IResult> SearchAsync(HttpContext context, ParallelState state)
    {
        if (state.ApiKey.Length == 0 || context.Request.Headers[KeyHeader].ToString() != state.ApiKey)
        {
            return Results.Json(new { code = 16, message = "Invalid API key (C.1)" }, statusCode: StatusCodes.Status401Unauthorized);
        }
        JsonElement body;
        try
        {
            using var document = await JsonDocument.ParseAsync(context.Request.Body, cancellationToken: context.RequestAborted);
            body = document.RootElement.Clone();
        }
        catch (JsonException)
        {
            return Refused(StatusCodes.Status422UnprocessableEntity, "Request validation error");
        }
        if (Queries(body) is not [_, ..] queries || body.TryGetProperty("max_results", out _))
        {
            return Refused(StatusCodes.Status422UnprocessableEntity, "Request validation error");
        }
        var generation = state.Search(body, queries);
        if (queries.Any(query => query.Contains(OutOfCredits, StringComparison.Ordinal)))
        {
            return Refused(StatusCodes.Status402PaymentRequired, "Insufficient credits");
        }
        var asked = string.Join(", ", queries);
        return Results.Json(
            new
            {
                search_id = $"search_twin_{generation}",
                results = Enumerable
                    .Range(1, Math.Min(MaxResults(body), MostResults))
                    .Select(found => new
                    {
                        url = $"https://search.example/{generation}/{found}",
                        title = $"Search result {found}",
                        publish_date = "2026-11-20",
                        excerpts = new[] { $"What the web says about {asked}, page {found}." },
                    }),
                warnings = (string[]?)null,
                usage = new[] { new { name = "sku_search", count = 1 } },
                session_id = $"session_twin_{generation}",
            }
        );
    }

    private static IReadOnlyList<string> Queries(JsonElement body) =>
        body.ValueKind == JsonValueKind.Object
        && body.TryGetProperty("search_queries", out var queries)
        && queries.ValueKind == JsonValueKind.Array
        && queries.EnumerateArray().All(query => query.ValueKind == JsonValueKind.String && query.GetString()?.Trim().Length > 0)
            ? [.. queries.EnumerateArray().Select(query => query.GetString() ?? "")]
            : [];

    private static int MaxResults(JsonElement body) =>
        body.TryGetProperty("advanced_settings", out var settings)
        && settings.ValueKind == JsonValueKind.Object
        && settings.TryGetProperty("max_results", out var most)
        && most.ValueKind == JsonValueKind.Number
            ? most.GetInt32()
            : DefaultResults;

    private static IResult Refused(int status, string message) =>
        Results.Json(new { type = "error", error = new { ref_id = $"twin-{Guid.NewGuid():N}", message } }, statusCode: status);
}
