using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Suwstocks.Twins.Perplexity;

internal static class PerplexityEndpoints
{
    public const string OutOfCredits = "out-of-credits";

    private const int DefaultResults = 10;
    private const int MostQueries = 5;
    private const int MostResults = 20;
    private const int DaysBack = 365;

    private static readonly JsonSerializerOptions Omitted = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static void MapPerplexity(this IEndpointRouteBuilder routes)
    {
        routes.MapPost("/search", SearchAsync);
        routes.MapGet("/twin/searches", (PerplexityState state) => state.Searches);
    }

    private static async Task<IResult> SearchAsync(HttpContext context, PerplexityState state, TimeProvider clock)
    {
        if (state.ApiKey.Length == 0 || context.Request.Headers.Authorization.ToString() != $"Bearer {state.ApiKey}")
        {
            return Refused(
                StatusCodes.Status401Unauthorized,
                "invalid_api_key",
                "Invalid API key provided. Ensure your API key is correct and active."
            );
        }
        JsonElement body;
        try
        {
            using var document = await JsonDocument.ParseAsync(context.Request.Body, cancellationToken: context.RequestAborted);
            body = document.RootElement.Clone();
        }
        catch (JsonException)
        {
            return Invalid("the body is not JSON");
        }
        if (Queries(body) is not [_, ..] queries || queries.Count > MostQueries)
        {
            return Invalid($"query validation: between 1 and {MostQueries} queries allowed");
        }
        var generation = state.Search(body, queries);
        var results = MaxResults(body);
        if (results is < 1 or > MostResults)
        {
            return Invalid($"max_results must be between 1 and {MostResults}");
        }
        var snapshot = body.TryGetProperty("snapshot_as_of", out var asked);
        if (snapshot)
        {
            var now = clock.GetUtcNow();
            if (SnapshotAsOf(asked) is not { } asOf || asOf > now || asOf < now.AddDays(-DaysBack))
            {
                return Invalid($"snapshot_as_of must be an RFC 3339 time, not in the future and not more than {DaysBack} days ago");
            }
            if (body.TryGetProperty("search_recency_filter", out _))
            {
                return Invalid("snapshot_as_of cannot be combined with search_recency_filter");
            }
            if (!state.TakeTimeMachineRequest())
            {
                return Refused(StatusCodes.Status429TooManyRequests, "request_rate_limit_exceeded", "Time Machine request limit reached");
            }
        }
        if (queries.Any(query => query.Contains(OutOfCredits, StringComparison.Ordinal)))
        {
            return Refused(StatusCodes.Status402PaymentRequired, "insufficient_quota", "Insufficient credits");
        }
        var about = string.Join(", ", queries);
        return Results.Json(
            new
            {
                results = Enumerable
                    .Range(1, results)
                    .Select(found => new
                    {
                        title = $"Search result {found}",
                        url = $"https://search.example/{generation}/{found}",
                        snippet = $"What the web says about {about}, page {found}.",
                        date = "2026-11-20",
                        last_updated = !snapshot ? "2026-12-01" : null,
                    }),
                id = $"search-twin-{generation}",
            },
            Omitted
        );
    }

    private static IReadOnlyList<string> Queries(JsonElement body)
    {
        if (body.ValueKind != JsonValueKind.Object || !body.TryGetProperty("query", out var query))
        {
            return [];
        }
        IReadOnlyList<JsonElement> items = query.ValueKind == JsonValueKind.Array ? [.. query.EnumerateArray()] : [query];
        return items.All(item => item.ValueKind == JsonValueKind.String && item.GetString()?.Trim().Length > 0)
            ? [.. items.Select(item => item.GetString() ?? "")]
            : [];
    }

    private static int MaxResults(JsonElement body) =>
        body.TryGetProperty("max_results", out var most) && most.ValueKind == JsonValueKind.Number ? most.GetInt32() : DefaultResults;

    private static DateTimeOffset? SnapshotAsOf(JsonElement value) =>
        value.ValueKind == JsonValueKind.String
        && value.GetString() is { } text
        && text.Contains('T', StringComparison.Ordinal)
        && (text.EndsWith('Z') || text.LastIndexOfAny(['+', '-']) > text.IndexOf('T', StringComparison.Ordinal))
        && DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out var asOf)
            ? asOf
            : null;

    private static IResult Invalid(string message) => Refused(StatusCodes.Status400BadRequest, "invalid_request", message);

    private static IResult Refused(int status, string type, string message) =>
        Results.Json(
            new
            {
                error = new
                {
                    message,
                    type,
                    code = status,
                },
            },
            statusCode: status
        );
}
