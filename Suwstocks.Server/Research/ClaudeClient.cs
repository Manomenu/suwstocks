using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Beta.Messages;
using Microsoft.Extensions.Options;
using Suwstocks.Ontology.Companies;
using Suwstocks.Server.Replay;

namespace Suwstocks.Server.Research;

internal sealed partial class ClaudeClient(
    HttpClient http,
    IOptions<AnthropicOptions> options,
    ModelPrices prices,
    IOptions<ReplayOptions> replay,
    ILogger<ClaudeClient> logger
) : IResearchModel, IDisposable
{
    private readonly AnthropicClient client = new()
    {
        ApiKey = options.Value.ApiKey,
        BaseUrl = options.Value.BaseUrl,
        HttpClient = http,
        MaxRetries = options.Value.MaxRetries,
    };

    private const int MostPauses = 5;
    private const string CreditBalance = "credit balance";
    private const string ToolChanges = "inline-tools-2026-09-15";
    private const string EffortChanges = "mid-conversation-output-config-2026-07-01";
    private const string WebSearchTool = "web_search";
    private const string WebFetchTool = "web_fetch";
    private const string CodeExecutionTool = "code_execution";
    private static readonly HashSet<string> ScriptTools = [CodeExecutionTool, "bash_code_execution", "text_editor_code_execution"];

    public string Name => options.Value.Chosen.Name;

    public async Task<ServiceReply<ModelReply, ModelRefusal>> CompleteAsync(
        IReadOnlyList<ChatMessage> messages,
        IReadOnlyList<ChatTool> tools,
        IReadOnlySet<string>? offered,
        string? forcedTool,
        ModelThinking thinking,
        CancellationToken cancellationToken
    )
    {
        if (options.Value.ApiKey.Length == 0)
        {
            LogNoKey();
            return Refused(ModelFailure.NotConfigured, null);
        }
        if (await prices.PriceAsync(cancellationToken) is not { } price)
        {
            return Refused(ModelFailure.PriceUnknown, null);
        }
        List<OfferedTool> offeredTools = [.. Tools(tools)];
        List<BetaMessageParam> conversation =
        [
            .. Conversation(messages, [.. offeredTools.Where(tool => tool.Web).Select(tool => tool.Name)]),
        ];
        List<BetaContentBlock> content = [];
        var container = messages.LastOrDefault(message => message.Container is not null)?.Container;
        long input = 0,
            cacheWrite = 0,
            cacheRead = 0,
            output = 0,
            searches = 0;
        TokenUsage Paid()
        {
            return new(
                (int)(input + cacheWrite + cacheRead),
                (int)output,
                (int)(input + cacheWrite + cacheRead + output),
                price.Of(input, cacheWrite, cacheRead, output, searches),
                (int)searches
            );
        }
        try
        {
            for (var pause = 0; ; pause++)
            {
                var reply = await client.Beta.Messages.Create(
                    Request(messages, conversation, offeredTools, thinking, container),
                    cancellationToken
                );
                content.AddRange(reply.Content);
                container = reply.Container?.ID ?? container;
                input += reply.Usage.InputTokens;
                cacheWrite += reply.Usage.CacheCreationInputTokens ?? 0;
                cacheRead += reply.Usage.CacheReadInputTokens ?? 0;
                output += reply.Usage.OutputTokens;
                searches += reply.Usage.ServerToolUse?.WebSearchRequests ?? 0;
                if (reply.StopReason == BetaStopReason.PauseTurn && pause < MostPauses)
                {
                    conversation.Add(new BetaAssistantMessageParam { Content = Params(reply.Content) });
                    continue;
                }
                return ServiceReply<ModelReply, ModelRefusal>.Of(
                    new ModelReply(Message(content) with { Container = container }, FinishOf(reply.StopReason), Paid(), Scripts(content))
                );
            }
        }
        catch (AnthropicApiException error)
        {
            LogRefused(error.GetType().Name, error.Message);
            return Refused(FailureOf(error), content.Count > 0 ? Paid() : null);
        }
        catch (Exception error)
            when (error is AnthropicException or HttpRequestException or OperationCanceledException
                && !cancellationToken.IsCancellationRequested
            )
        {
            LogNoAnswer(error.GetType().Name);
            return Refused(ModelFailure.Unavailable, content.Count > 0 ? Paid() : null);
        }
    }

    private static ServiceReply<ModelReply, ModelRefusal> Refused(ModelFailure failure, TokenUsage? paid) =>
        ServiceReply<ModelReply, ModelRefusal>.Of(new ModelRefusal(failure, paid));

    public void Dispose() => client.Dispose();

    private MessageCreateParams Request(
        IReadOnlyList<ChatMessage> messages,
        IReadOnlyList<BetaMessageParam> conversation,
        IReadOnlyList<OfferedTool> tools,
        ModelThinking thinking,
        string? container
    ) =>
        new()
        {
            Betas = [ToolChanges, EffortChanges],
            Container = container is { } id ? (Container)id : null,
            Model = options.Value.Model,
            MaxTokens = options.Value.MaxReplyTokens,
            System = messages
                .Where(message => message.Role == ChatRole.System)
                .Select(message => new BetaTextBlockParam { Text = message.Content ?? "" })
                .ToList(),
            Messages = [.. conversation],
            Tools = [.. tools.Select(tool => tool.Tool)],
            OutputConfig = thinking switch
            {
                ModelThinking.Default => null,
                ModelThinking.Medium => new BetaOutputConfig { Effort = Effort.Medium },
                ModelThinking.High => new BetaOutputConfig { Effort = Effort.High },
                _ => throw new UnreachableException($"The thinking {thinking} has no effort: add it here."),
            },
            CacheControl = new BetaCacheControlEphemeral(),
        };

    private IEnumerable<OfferedTool> Tools(IEnumerable<ChatTool> tools)
    {
        foreach (var tool in tools)
        {
            if (tool.Function is not { } function)
            {
                continue;
            }
            var web = function.Name == ResearchTools.WebSearch;
            if (web && !replay.Value.Enabled)
            {
                yield return new OfferedTool(WebSearchTool, new BetaWebSearchTool20260209(), Web: true);
                yield return new OfferedTool(WebFetchTool, new BetaWebFetchTool20260209(), Web: true);
                continue;
            }
            yield return new OfferedTool(
                function.Name,
                new BetaTool
                {
                    Name = function.Name,
                    Description = function.Description,
                    InputSchema = function.Parameters.Deserialize<InputSchema>()
                        ?? throw new UnreachableException($"The tool {function.Name} has no schema."),
                    AllowedCallers = [BetaToolAllowedCaller.Direct, BetaToolAllowedCaller.CodeExecution20260120],
                },
                web
            );
        }
        yield return new OfferedTool(CodeExecutionTool, new BetaCodeExecutionTool20260521(), Web: false);
    }

    private static IEnumerable<BetaMessageParam> Conversation(IReadOnlyList<ChatMessage> messages, IReadOnlyList<string> webTools)
    {
        List<BetaContentBlockParam> asked = [];
        HashSet<string> fromScripts = [];
        var answersScript = false;
        foreach (var message in messages)
        {
            switch (message.Role)
            {
                case ChatRole.System:
                    break;
                case ChatRole.User:
                    asked.Add(new BetaTextBlockParam { Text = message.Content ?? "" });
                    break;
                case ChatRole.Tool:
                    answersScript |= fromScripts.Contains(message.ToolCallId ?? "");
                    asked.Add(
                        message.Shown is { } shown
                            ? Showing(message.ToolCallId ?? "", message.Content ?? "", shown)
                            : new BetaToolResultBlockParam { ToolUseID = message.ToolCallId ?? "", Content = message.Content ?? "" }
                    );
                    break;
                case ChatRole.Assistant or ChatRole.Closing:
                    foreach (var turn in Asked(asked, answersScript))
                    {
                        yield return turn;
                    }
                    asked = [];
                    answersScript = false;
                    fromScripts.UnionWith((message.ToolCalls ?? []).Where(call => call.Script is not null).Select(call => call.Id));
                    foreach (var said in message.Role == ChatRole.Closing ? Closing(webTools) : Assistant(message))
                    {
                        yield return said;
                    }
                    break;
                default:
                    throw new UnreachableException($"The role {message.Role} has no Claude message: add it here.");
            }
        }
        foreach (var turn in Asked(asked, answersScript))
        {
            yield return turn;
        }
    }

    private static IEnumerable<BetaMessageParam> Asked(List<BetaContentBlockParam> asked, bool answersScript)
    {
        if (asked.Count == 0)
        {
            yield break;
        }
        if (!answersScript)
        {
            yield return new BetaUserMessageParam { Content = asked };
            yield break;
        }
        List<BetaContentBlockParam> results = [.. asked.Where(block => !block.TryPickText(out _))];
        yield return new BetaUserMessageParam { Content = results };
        List<SystemMessageContentBlock> said =
        [
            .. asked
                .Select(block => block.TryPickText(out var text) ? text : null)
                .OfType<BetaTextBlockParam>()
                .Select(text => (SystemMessageContentBlock)text),
        ];
        if (said.Count > 0)
        {
            yield return new BetaSystemMessageParam { Content = said };
        }
    }

    private static BetaContentBlockParam Showing(string id, string text, Shown shown) =>
        JsonSerializer.Deserialize<BetaContentBlockParam>(
            new JsonObject
            {
                ["type"] = "tool_result",
                ["tool_use_id"] = id,
                ["content"] = new JsonArray(
                    new JsonObject { ["type"] = "text", ["text"] = text },
                    new JsonObject
                    {
                        ["type"] = shown.Pdf ? "document" : "image",
                        ["source"] = new JsonObject
                        {
                            ["type"] = "base64",
                            ["media_type"] = shown.MediaType,
                            ["data"] = shown.Base64,
                        },
                    }
                ),
            }.ToJsonString()
        ) ?? throw new JsonException("a shown document makes no tool result");

    private static IEnumerable<BetaMessageParam> Assistant(ChatMessage message) =>
        [new BetaAssistantMessageParam { Content = Answered(message) }];

    private static IEnumerable<BetaMessageParam> Closing(IReadOnlyList<string> webTools)
    {
        if (webTools.Count > 0)
        {
            yield return new BetaSystemMessageParam
            {
                Content = webTools
                    .Select(name =>
                        (SystemMessageContentBlock)new BetaRequestToolRemovalBlock { Tool = new BetaToolChangeToolReference(name) }
                    )
                    .ToList(),
            };
        }
        yield return new BetaSystemMessageParam
        {
            Content = new List<SystemMessageContentBlock>(),
            OutputConfig = new BetaSystemMessageOutputConfig { Effort = BetaSystemMessageOutputConfigEffort.Low },
        };
    }

    private static List<BetaContentBlockParam> Answered(ChatMessage message)
    {
        if (message.Native is { } native)
        {
            return native.Deserialize<List<BetaContentBlockParam>>() ?? [];
        }
        List<BetaContentBlockParam> blocks = message.Content is { Length: > 0 } text ? [new BetaTextBlockParam { Text = text }] : [];
        foreach (var call in message.ToolCalls ?? [])
        {
            blocks.Add(
                new BetaToolUseBlockParam
                {
                    ID = call.Id,
                    Name = call.Function.Name,
                    Input = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(call.Function.Arguments) ?? [],
                }
            );
        }
        return blocks;
    }

    private static List<BetaContentBlockParam> Params(IEnumerable<BetaContentBlock> content) =>
        [
            .. content.Select(block =>
                JsonSerializer.Deserialize<BetaContentBlockParam>(JsonSerializer.Serialize(block))
                ?? throw new JsonException("an empty block")
            ),
        ];

    private static ChatMessage Message(IReadOnlyList<BetaContentBlock> content)
    {
        var texts = content.Select(block => block.TryPickText(out var text) ? text.Text : null).OfType<string>().ToList();
        List<ToolCall> calls =
        [
            .. content
                .Select(block => block.TryPickToolUse(out var use) ? use : null)
                .OfType<BetaToolUseBlock>()
                .Select(use => new ToolCall(
                    use.ID,
                    "function",
                    new ToolFunction(use.Name, JsonSerializer.Serialize(use.Input)),
                    ScriptOf(JsonSerializer.SerializeToElement(use))
                )),
        ];
        return new ChatMessage(ChatRole.Assistant, texts.Count == 0 ? null : string.Concat(texts), calls.Count == 0 ? null : calls)
        {
            Native = JsonSerializer.SerializeToElement(content),
        };
    }

    private static string? ScriptOf(JsonElement block) =>
        block.TryGetProperty("caller", out var caller)
        && caller.ValueKind == JsonValueKind.Object
        && caller.TryGetProperty("tool_id", out var id)
            ? id.GetString()
            : null;

    private static List<RanScript> Scripts(IReadOnlyList<BetaContentBlock> content) =>
        [
            .. content
                .Select(block => JsonSerializer.SerializeToElement(block))
                .Where(block =>
                    block.GetProperty("type").GetString() == "server_tool_use"
                    && ScriptTools.Contains(block.GetProperty("name").GetString() ?? "")
                )
                .Select(block => new RanScript(
                    block.GetProperty("id").GetString() ?? "",
                    block.GetProperty("name").GetString() ?? "",
                    block.GetProperty("input").Clone()
                )),
        ];

    private static FinishReason FinishOf(BetaStopReason? reason) =>
        reason switch
        {
            BetaStopReason.ToolUse => FinishReason.ToolCalls,
            BetaStopReason.MaxTokens or BetaStopReason.ModelContextWindowExceeded => FinishReason.Length,
            BetaStopReason.Refusal => FinishReason.ContentFilter,
            BetaStopReason.EndTurn or BetaStopReason.StopSequence or BetaStopReason.PauseTurn or null => FinishReason.Stop,
            BetaStopReason.Compaction => throw new UnreachableException(
                "The research never asks for compaction, so no reply stops for it."
            ),
            _ => throw new UnreachableException($"The stop reason {reason} has no finish reason: add it here."),
        };

    private static ModelFailure FailureOf(AnthropicApiException error) =>
        error switch
        {
            AnthropicUnauthorizedException => ModelFailure.NotConfigured,
            AnthropicPaymentRequiredException => ModelFailure.OutOfCredits,
            AnthropicBadRequestException when error.Message.Contains(CreditBalance, StringComparison.OrdinalIgnoreCase) =>
                ModelFailure.OutOfCredits,
            AnthropicRateLimitException => ModelFailure.RateLimited,
            Anthropic5xxException => ModelFailure.Unavailable,
            _ => ModelFailure.Rejected,
        };

    [LoggerMessage(Level = LogLevel.Warning, Message = "The Claude API has no API key: set Anthropic__ApiKey in .env")]
    private partial void LogNoKey();

    [LoggerMessage(Level = LogLevel.Warning, Message = "The Claude API refused the request ({Kind}): {Error}")]
    private partial void LogRefused(string kind, string error);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The Claude API did not answer: {Kind}")]
    private partial void LogNoAnswer(string kind);
}
