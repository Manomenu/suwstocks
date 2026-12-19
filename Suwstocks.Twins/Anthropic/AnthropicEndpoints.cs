using System.Diagnostics;
using System.Text.Json;
using Suwstocks.Twins.OpenRouter;

namespace Suwstocks.Twins.Anthropic;

internal static class AnthropicEndpoints
{
    private const string BearerPrefix = "Bearer ";
    private const int CharactersPerToken = 4;
    private const string WebSearch = "web_search";
    private static readonly string[] ToolChanges = ["inline-tools-2026-09-15", "mid-conversation-tool-changes-2026-07-01"];
    private const string EffortChanges = "mid-conversation-output-config-2026-07-01";
    private const string Container = "container_twin";
    private const string ScriptCaller = "code_execution_20260120";

    private static readonly JsonSerializerOptions Wire = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
    };

    public static void MapAnthropic(this IEndpointRouteBuilder routes)
    {
        routes.MapPost("/v1/messages", CreateAsync);
        routes.MapPost("/twin/script", (ModelTurn[] turns, AnthropicState state) =>
        {
            state.Script(turns);
            return Results.NoContent();
        });
        routes.MapGet("/twin/requests", (AnthropicState state) => state.Received);
    }

    private static async Task<IResult> CreateAsync(HttpContext context, AnthropicState state, TimeProvider clock)
    {
        var key = context.Request.Headers["x-api-key"].ToString();
        var bearer = context.Request.Headers.Authorization.ToString();
        if (key.Length == 0 && bearer.StartsWith(BearerPrefix, StringComparison.Ordinal))
        {
            key = bearer[BearerPrefix.Length..];
        }
        if (key != state.ApiKey || key.Length == 0)
        {
            return Error(StatusCodes.Status401Unauthorized, "invalid x-api-key");
        }
        JsonElement body;
        try
        {
            using var document = await JsonDocument.ParseAsync(context.Request.Body, cancellationToken: context.RequestAborted);
            body = document.RootElement.Clone();
        }
        catch (JsonException)
        {
            return Error(StatusCodes.Status400BadRequest, "The request body is not valid JSON");
        }
        var betas = context.Request.Headers["anthropic-beta"].ToString().Split(',', StringSplitOptions.TrimEntries);
        if ((Problem(body, state) ?? SystemProblem(body, betas) ?? ScriptProblem(body)) is { } problem)
        {
            return Error(StatusCodes.Status400BadRequest, problem);
        }
        var (turn, generation) = state.Answer(body);
        if (turn.DelayMs > 0)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(turn.DelayMs), clock, context.RequestAborted);
        }
        return turn.Kind switch
        {
            ModelTurnKind.Fails => Error(turn.Status, turn.Text),
            ModelTurnKind.FailsDuringGeneration => Error(StatusCodes.Status500InternalServerError, turn.Text),
            ModelTurnKind.Says or ModelTurnKind.CallsTools or ModelTurnKind.Refuses or ModelTurnKind.Pauses => Results.Json(
                Message(body, Withdrawn(body).Contains(WebSearch) ? turn with { Searches = 0 } : turn, generation),
                Wire
            ),
            _ => throw new UnreachableException($"The turn {turn.Kind} has no answer: add it here."),
        };
    }

    private static string? Problem(JsonElement body, AnthropicState state)
    {
        if (body.ValueKind != JsonValueKind.Object || !body.TryGetProperty("max_tokens", out _))
        {
            return "max_tokens: Field required";
        }
        if (!body.TryGetProperty("model", out var model) || !state.Models.Contains(model.GetString() ?? ""))
        {
            return $"model: {(body.TryGetProperty("model", out var named) ? named.GetString() : "none")} is not a model";
        }
        if (
            !body.TryGetProperty("messages", out var messages)
            || messages.ValueKind != JsonValueKind.Array
            || messages.GetArrayLength() == 0
        )
        {
            return "messages: at least one message is required";
        }
        if (body.TryGetProperty("tool_choice", out var choice) && choice.GetProperty("type").GetString() is "any" or "tool")
        {
            return "Thinking may not be enabled when tool_choice forces tool use.";
        }
        if (
            body.TryGetProperty("temperature", out _)
            || (body.TryGetProperty("thinking", out var thinking) && thinking.GetProperty("type").GetString() == "disabled")
        )
        {
            return "temperature and disabled thinking are not supported on this model";
        }
        if (body.TryGetProperty("tools", out var tools) && tools.ValueKind == JsonValueKind.Array)
        {
            var index = 0;
            foreach (var tool in tools.EnumerateArray())
            {
                if (
                    tool.TryGetProperty("input_schema", out var schema)
                    && !(
                        schema.TryGetProperty("type", out var kind)
                        && kind.ValueKind == JsonValueKind.String
                        && kind.GetString() == "object"
                    )
                )
                {
                    return $"tools.{index}.custom.input_schema.type: Input should be 'object'";
                }
                index++;
            }
        }
        var called = new HashSet<string>(StringComparer.Ordinal);
        foreach (var message in messages.EnumerateArray())
        {
            if (message.GetProperty("content") is not { ValueKind: JsonValueKind.Array } blocks)
            {
                continue;
            }
            foreach (var block in blocks.EnumerateArray())
            {
                var type = block.GetProperty("type").GetString();
                if (type == "tool_use")
                {
                    called.Add(block.GetProperty("id").GetString() ?? "");
                }
                if (type == "tool_result" && !called.Contains(block.GetProperty("tool_use_id").GetString() ?? ""))
                {
                    return "tool_result block(s) provided when previous message does not have corresponding tool_use block(s)";
                }
                if (
                    type == "thinking"
                    && !(block.GetProperty("signature").GetString() ?? "").StartsWith("twin-signature-", StringComparison.Ordinal)
                )
                {
                    return "Invalid `signature` in `thinking` block";
                }
                if (
                    type == "thinking"
                    && !(block.GetProperty("signature").GetString() ?? "").EndsWith($"-{ToolNames(body)}", StringComparison.Ordinal)
                )
                {
                    return "Invalid `signature` in `thinking` block. The block is bound to a different conversation. The `tools` list differs from the one this block was created with.";
                }
            }
        }
        return null;
    }

    private static string? SystemProblem(JsonElement body, string[] betas)
    {
        var messages = body.GetProperty("messages").EnumerateArray().ToList();
        var declared = ToolNames(body).Split('+').ToHashSet(StringComparer.Ordinal);
        for (var index = 0; index < messages.Count; index++)
        {
            var message = messages[index];
            if (message.GetProperty("role").GetString() != "system")
            {
                continue;
            }
            var content = message.GetProperty("content");
            List<JsonElement> blocks = content.ValueKind == JsonValueKind.Array ? [.. content.EnumerateArray()] : [];
            if (message.TryGetProperty("output_config", out _) && !betas.Contains(EffortChanges))
            {
                return $"messages.{index}.output_config: Extra inputs are not permitted";
            }
            foreach (var block in blocks)
            {
                if (block.GetProperty("type").GetString() != "tool_removal")
                {
                    continue;
                }
                if (!ToolChanges.Any(betas.Contains))
                {
                    return $"messages.{index}.content: tool_removal blocks require a mid-conversation tool changes beta";
                }
                if (!declared.Contains(block.GetProperty("tool").GetProperty("name").GetString() ?? ""))
                {
                    return $"messages.{index}: tool_reference names a tool that is not declared in tools";
                }
            }
            if (blocks.Count == 0 && content.ValueKind == JsonValueKind.Array)
            {
                continue;
            }
            var first = index;
            while (first > 0 && messages[first - 1].GetProperty("role").GetString() == "system")
            {
                first--;
            }
            var last = index;
            while (last + 1 < messages.Count && messages[last + 1].GetProperty("role").GetString() == "system")
            {
                last++;
            }
            if (first == 0 || messages[first - 1].GetProperty("role").GetString() != "user")
            {
                return $"messages.{index}: a system message with content must follow a user turn";
            }
            if (last + 1 < messages.Count && messages[last + 1].GetProperty("role").GetString() != "assistant")
            {
                return $"messages.{index}: a system message with content must end messages or be followed by an assistant turn";
            }
        }
        return null;
    }

    private static string? ScriptProblem(JsonElement body)
    {
        var messages = body.GetProperty("messages").EnumerateArray().ToList();
        var fromScripts = false;
        for (var index = 0; index < messages.Count; index++)
        {
            var content = messages[index].GetProperty("content");
            if (content.ValueKind != JsonValueKind.Array)
            {
                continue;
            }
            var calledFromScript = content
                .EnumerateArray()
                .Any(block =>
                    block.GetProperty("type").GetString() == "tool_use"
                    && block.TryGetProperty("caller", out var caller)
                    && caller.GetProperty("type").GetString() == ScriptCaller
                );
            if (!calledFromScript)
            {
                continue;
            }
            fromScripts = true;
            if (
                index + 1 < messages.Count
                && messages[index + 1].GetProperty("content") is { ValueKind: JsonValueKind.Array } answer
                && answer.EnumerateArray().Any(block => block.GetProperty("type").GetString() != "tool_result")
            )
            {
                return $"messages.{index + 1}: when responding to programmatic tool calls, the user message must contain only tool_result blocks";
            }
        }
        if (fromScripts && !(body.TryGetProperty("container", out var container) && container.GetString() == Container))
        {
            return "container: a request that continues a code execution must name its container";
        }
        return null;
    }

    private static HashSet<string> Withdrawn(JsonElement body) =>
        body.GetProperty("messages")
            .EnumerateArray()
            .Where(message => message.GetProperty("role").GetString() == "system")
            .Select(message => message.GetProperty("content"))
            .Where(content => content.ValueKind == JsonValueKind.Array)
            .SelectMany(content => content.EnumerateArray())
            .Where(block => block.GetProperty("type").GetString() == "tool_removal")
            .Select(block => block.GetProperty("tool").GetProperty("name").GetString() ?? "")
            .ToHashSet(StringComparer.Ordinal);

    private static string ToolNames(JsonElement body) =>
        body.TryGetProperty("tools", out var tools) && tools.ValueKind == JsonValueKind.Array
            ? string.Join("+", tools.EnumerateArray().Select(tool => tool.TryGetProperty("name", out var name) ? name.GetString() : ""))
            : "";

    private static object Message(JsonElement body, ModelTurn turn, int generation)
    {
        List<object> content =
        [
            new
            {
                Type = "thinking",
                Thinking = "",
                Signature = $"twin-signature-{generation}-{ToolNames(body)}",
            },
        ];
        for (var search = 0; search < turn.Searches; search++)
        {
            var id = $"srvtoolu_twin_{generation}_{search}";
            content.Add(
                new
                {
                    Type = "server_tool_use",
                    Id = id,
                    Name = "web_search",
                    Input = new { Query = $"search {search}" },
                }
            );
            content.Add(
                new
                {
                    Type = "web_search_tool_result",
                    ToolUseId = id,
                    Content = new[]
                    {
                        new
                        {
                            Type = "web_search_result",
                            Url = $"https://search.example/{generation}/{search}",
                            Title = $"Search result {search}",
                            EncryptedContent = "twin-encrypted",
                        },
                    },
                }
            );
        }
        var script = turn.Code is not null ? $"srvtoolu_twin_script_{generation}" : null;
        if (script is not null)
        {
            content.Add(
                new
                {
                    Type = "server_tool_use",
                    Id = script,
                    Name = "code_execution",
                    Input = new { turn.Code },
                }
            );
        }
        if (turn.Kind is ModelTurnKind.Says && turn.Text.Length > 0)
        {
            content.Add(new { Type = "text", turn.Text });
        }
        content.AddRange(
            (turn.Kind == ModelTurnKind.CallsTools ? turn.Calls ?? [] : []).Select(
                (call, index) =>
                    (object)
                        new
                        {
                            Type = "tool_use",
                            Id = $"toolu_twin_{generation}_{index}",
                            call.Name,
                            Input = JsonDocument.Parse(call.Arguments).RootElement.Clone(),
                            Caller = script is null ? (object)new { Type = "direct" } : new { Type = ScriptCaller, ToolId = script },
                        }
            )
        );
        var stop = turn.Kind switch
        {
            ModelTurnKind.CallsTools => "tool_use",
            ModelTurnKind.Refuses => "refusal",
            ModelTurnKind.Pauses => "pause_turn",
            ModelTurnKind.Says or ModelTurnKind.Fails or ModelTurnKind.FailsDuringGeneration => "end_turn",
            _ => throw new UnreachableException($"The turn {turn.Kind} has no stop reason: add it here."),
        };
        var output = turn.OutputTokens
            ?? Math.Max(1, (turn.Text.Length + (turn.Calls ?? []).Sum(call => call.Arguments.Length)) / CharactersPerToken);
        return new
        {
            Id = $"msg_twin_{generation}",
            Type = "message",
            Role = "assistant",
            Model = body.GetProperty("model").GetString(),
            Content = content,
            StopReason = stop,
            StopSequence = (string?)null,
            Container = script is null ? null : new { Id = Container, ExpiresAt = DateTimeOffset.UnixEpoch.AddYears(100) },
            Usage = new
            {
                InputTokens = turn.PromptTokens ?? (body.GetRawText().Length / CharactersPerToken),
                OutputTokens = output,
                CacheCreationInputTokens = turn.CacheWriteTokens ?? 0,
                CacheReadInputTokens = turn.CacheReadTokens ?? 0,
                ServerToolUse = new { WebSearchRequests = turn.Searches, WebFetchRequests = 0 },
            },
        };
    }

    private static IResult Error(int status, string message) =>
        Results.Json(new { Type = "error", Error = new { Type = ErrorType(status), Message = message } }, Wire, statusCode: status);

    private static string ErrorType(int status) =>
        status switch
        {
            StatusCodes.Status400BadRequest => "invalid_request_error",
            StatusCodes.Status401Unauthorized => "authentication_error",
            StatusCodes.Status402PaymentRequired => "billing_error",
            StatusCodes.Status403Forbidden => "permission_error",
            StatusCodes.Status404NotFound => "not_found_error",
            StatusCodes.Status413PayloadTooLarge => "request_too_large",
            StatusCodes.Status429TooManyRequests => "rate_limit_error",
            529 => "overloaded_error",
            _ => "api_error",
        };
}
