using System.Diagnostics;
using System.Text.Json;

namespace Suwstocks.Twins.OpenRouter;

internal static class OpenRouterEndpoints
{
    private const string BearerPrefix = "Bearer ";
    private const int CharactersPerToken = 4;
    private const string PausesOnlyOnClaude = "A paused turn belongs to the Claude API: script the OpenRouter twin with another turn.";

    private static readonly JsonSerializerOptions Wire = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
    };

    public static void MapOpenRouter(this IEndpointRouteBuilder routes)
    {
        routes.MapPost("/api/v1/chat/completions", CompleteAsync);
        routes.MapGet("/api/v1/models", (OpenRouterState state) => Results.Json(ModelList.Listed(state), Wire));
        routes.MapPost("/twin/script", (ModelTurn[] turns, OpenRouterState state) =>
        {
            state.Script(turns);
            return Results.NoContent();
        });
        routes.MapGet("/twin/requests", (OpenRouterState state) => state.Received.Select(request => request.Body));
        routes.MapGet("/twin/searches", (OpenRouterState state) => state.Searches);
    }

    private static async Task<IResult> CompleteAsync(HttpContext context, OpenRouterState state, TimeProvider clock)
    {
        var header = context.Request.Headers.Authorization.ToString();
        if (!header.StartsWith(BearerPrefix, StringComparison.Ordinal) || header.Length == BearerPrefix.Length)
        {
            return Error(StatusCodes.Status401Unauthorized, "Missing Authentication header");
        }
        if (header[BearerPrefix.Length..] != state.ApiKey)
        {
            return Error(StatusCodes.Status401Unauthorized, "User not found.");
        }
        JsonElement body;
        try
        {
            using var document = await JsonDocument.ParseAsync(context.Request.Body, cancellationToken: context.RequestAborted);
            body = document.RootElement.Clone();
        }
        catch (JsonException)
        {
            return Error(StatusCodes.Status400BadRequest, "The request body is not JSON");
        }
        if (Problem(body, state) is { } problem)
        {
            return Error(StatusCodes.Status400BadRequest, problem);
        }
        if (OfferedTools.WebResults(body) is { } results)
        {
            if (!OfferedTools.SearchesWithExa(body))
            {
                return Error(StatusCodes.Status400BadRequest, "the twin searches only with engine exa, whose price is per request");
            }
            return Results.Json(Searched(body, results, state.Search(body), state, clock), Wire);
        }
        var (turn, generation) = state.Answer(body);
        if (turn.DelayMs > 0)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(turn.DelayMs), clock, context.RequestAborted);
        }
        return turn.Kind switch
        {
            ModelTurnKind.Fails => Error(turn.Status, turn.Text),
            ModelTurnKind.FailsDuringGeneration => Results.Json(
                new { Error = new { Code = StatusCodes.Status502BadGateway, Message = turn.Text } },
                Wire
            ),
            ModelTurnKind.Says or ModelTurnKind.CallsTools or ModelTurnKind.Refuses => Results.Json(
                Completion(body, turn, generation, state, clock),
                Wire
            ),
            ModelTurnKind.Pauses => throw new UnreachableException(PausesOnlyOnClaude),
            _ => throw new UnreachableException($"The turn {turn.Kind} has no answer: add it here."),
        };
    }

    private static string? Problem(JsonElement body, OpenRouterState state)
    {
        if (
            body.ValueKind != JsonValueKind.Object
            || !body.TryGetProperty("messages", out var messages)
            || messages.ValueKind != JsonValueKind.Array
            || messages.GetArrayLength() == 0
        )
        {
            return "messages: an array of at least one message is required";
        }
        if (body.TryGetProperty("model", out var model) && !state.Models.Contains(model.GetString() ?? ""))
        {
            return $"{model.GetString()} is not a valid model ID";
        }
        var called = new HashSet<string>(StringComparer.Ordinal);
        foreach (var message in messages.EnumerateArray())
        {
            if (message.TryGetProperty("tool_calls", out var calls) && calls.ValueKind == JsonValueKind.Array)
            {
                called.UnionWith(calls.EnumerateArray().Select(call => call.GetProperty("id").GetString() ?? ""));
            }
            if (
                message.GetProperty("role").GetString() == "tool"
                && !called.Contains(message.TryGetProperty("tool_call_id", out var id) ? id.GetString() ?? "" : "")
            )
            {
                return "a message with role tool must answer a tool call of an earlier assistant message (tool_call_id)";
            }
        }
        return null;
    }

    private static object Completion(JsonElement body, ModelTurn turn, int generation, OpenRouterState state, TimeProvider clock)
    {
        var calls =
            turn.Kind == ModelTurnKind.CallsTools
                ? (turn.Calls ?? [])
                    .Select(
                        (call, index) =>
                            new
                            {
                                Id = $"call_twin_{generation}_{index}",
                                Type = "function",
                                Function = new { call.Name, call.Arguments },
                            }
                    )
                    .ToList()
                : null;
        var finish = turn.Kind switch
        {
            ModelTurnKind.CallsTools => "tool_calls",
            ModelTurnKind.Refuses => "content_filter",
            ModelTurnKind.Says or ModelTurnKind.Fails or ModelTurnKind.FailsDuringGeneration => "stop",
            ModelTurnKind.Pauses => throw new UnreachableException(PausesOnlyOnClaude),
            _ => throw new UnreachableException($"The turn {turn.Kind} has no finish reason: add it here."),
        };
        var promptTokens = turn.PromptTokens ?? (body.GetRawText().Length / CharactersPerToken);
        var completionTokens = Math.Max(1, (turn.Text.Length + (turn.Calls ?? []).Sum(call => call.Arguments.Length)) / CharactersPerToken);
        return new
        {
            Id = $"gen-twin-{generation}",
            Object = "chat.completion",
            Created = clock.GetUtcNow().ToUnixTimeSeconds(),
            Model = body.TryGetProperty("model", out var model) ? model.GetString() : state.Models.First(),
            Choices = new[]
            {
                new
                {
                    Index = 0,
                    Message = new
                    {
                        Role = "assistant",
                        Content = turn.Kind == ModelTurnKind.Says ? turn.Text : null,
                        Refusal = turn.Kind == ModelTurnKind.Refuses ? turn.Text : null,
                        ToolCalls = calls,
                    },
                    FinishReason = finish,
                    NativeFinishReason = finish,
                },
            },
            Usage = new
            {
                PromptTokens = promptTokens,
                CompletionTokens = completionTokens,
                TotalTokens = promptTokens + completionTokens,
                Cost = turn.Cost ?? ((promptTokens + completionTokens) * OpenRouterState.PricePerToken),
            },
        };
    }

    private static object Searched(JsonElement body, int results, int generation, OpenRouterState state, TimeProvider clock)
    {
        var query = body.GetProperty("messages")[0].GetProperty("content").GetString() ?? "";
        var pages = Enumerable
            .Range(1, results)
            .Select(found => new
            {
                Type = "url_citation",
                UrlCitation = new
                {
                    Url = $"https://search.example/{generation}/{found}",
                    Title = $"Search result {found}",
                    Content = $"What the web says about {query}, page {found}.",
                },
            })
            .ToList();
        var promptTokens = (body.GetRawText().Length + JsonSerializer.Serialize(pages, Wire).Length) / CharactersPerToken;
        const int CompletionTokens = 20;
        return new
        {
            Id = $"gen-twin-search-{generation}",
            Object = "chat.completion",
            Created = clock.GetUtcNow().ToUnixTimeSeconds(),
            Model = body.TryGetProperty("model", out var model) ? model.GetString() : state.Models.First(),
            Choices = new[]
            {
                new
                {
                    Index = 0,
                    Message = new
                    {
                        Role = "assistant",
                        Content = $"Found {results} pages.",
                        Annotations = pages,
                    },
                    FinishReason = "stop",
                    NativeFinishReason = "stop",
                },
            },
            Usage = new
            {
                PromptTokens = promptTokens,
                CompletionTokens,
                TotalTokens = promptTokens + CompletionTokens,
                Cost = OpenRouterState.ExaSearchCost + ((promptTokens + CompletionTokens) * OpenRouterState.PricePerToken),
                ServerToolUseDetails = new { WebSearchRequests = 1 },
            },
        };
    }

    private static IResult Error(int status, string message) =>
        Results.Json(new { Error = new { Code = status, Message = message } }, Wire, statusCode: status);
}
