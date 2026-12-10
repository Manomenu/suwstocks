using System.Diagnostics;
using System.Text.Json;
using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Messages;
using Microsoft.Extensions.Options;
using Suwstocks.Ontology.Companies;

namespace Suwstocks.Server.Research;

internal sealed partial class ClaudeClient(
    HttpClient http,
    IOptions<AnthropicOptions> options,
    ModelPrices prices,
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

    public string Name => options.Value.Chosen.Name;

    public async Task<ServiceReply<ModelReply, ModelRefusal>> CompleteAsync(
        IReadOnlyList<ChatMessage> messages,
        IReadOnlyList<ChatTool> tools,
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
        List<MessageParam> conversation = [.. Conversation(messages)];
        List<ContentBlock> content = [];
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
                searches > 0 ? new ServerToolUse((int)searches) : null
            );
        }
        try
        {
            for (var pause = 0; ; pause++)
            {
                var reply = await client.Messages.Create(Request(messages, conversation, tools, forcedTool, thinking), cancellationToken);
                content.AddRange(reply.Content);
                input += reply.Usage.InputTokens;
                cacheWrite += reply.Usage.CacheCreationInputTokens ?? 0;
                cacheRead += reply.Usage.CacheReadInputTokens ?? 0;
                output += reply.Usage.OutputTokens;
                searches += reply.Usage.ServerToolUse?.WebSearchRequests ?? 0;
                if (reply.StopReason == StopReason.PauseTurn && pause < MostPauses)
                {
                    conversation.Add(new AssistantMessageParam { Content = Params(reply.Content) });
                    continue;
                }
                return ServiceReply<ModelReply, ModelRefusal>.Of(new ModelReply(Message(content), FinishOf(reply.StopReason), Paid()));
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

    public Task<ServiceReply<WebSearchFound, ModelFailure>> SearchAsync(
        string query,
        int results,
        int replyTokens,
        CancellationToken cancellationToken
    ) => throw new UnreachableException("Claude searches the web with its own server tool, so the researcher never asks it to search.");

    private MessageCreateParams Request(
        IReadOnlyList<ChatMessage> messages,
        IReadOnlyList<MessageParam> conversation,
        IReadOnlyList<ChatTool> tools,
        string? forcedTool,
        ModelThinking thinking
    ) =>
        new()
        {
            Model = options.Value.Model,
            MaxTokens = options.Value.MaxReplyTokens,
            System = messages
                .Where(message => message.Role == ChatRole.System)
                .Select(message => new TextBlockParam { Text = message.Content ?? "" })
                .ToList(),
            Messages = [.. conversation],
            Tools = [.. Tools(forcedTool is null ? tools : [.. tools.Where(tool => tool.Function?.Name == forcedTool)])],
            OutputConfig = thinking switch
            {
                ModelThinking.Default => null,
                ModelThinking.Medium => new OutputConfig { Effort = Effort.Medium },
                ModelThinking.High => new OutputConfig { Effort = Effort.High },
                _ => throw new UnreachableException($"The thinking {thinking} has no effort: add it here."),
            },
            CacheControl = new CacheControlEphemeral(),
        };

    private static IEnumerable<ToolUnion> Tools(IEnumerable<ChatTool> tools)
    {
        foreach (var tool in tools)
        {
            if (tool.Function is not { } function)
            {
                continue;
            }
            if (function.Name == ResearchTools.WebSearch)
            {
                yield return new ToolUnion(new WebSearchTool20260209());
                yield return new ToolUnion(new WebFetchTool20260209());
                continue;
            }
            yield return new Tool
            {
                Name = function.Name,
                Description = function.Description,
                InputSchema = function.Parameters.Deserialize<InputSchema>()
                    ?? throw new UnreachableException($"The tool {function.Name} has no schema."),
            };
        }
    }

    private static IEnumerable<MessageParam> Conversation(IReadOnlyList<ChatMessage> messages)
    {
        List<ContentBlockParam> asked = [];
        foreach (var message in messages)
        {
            switch (message.Role)
            {
                case ChatRole.System:
                    break;
                case ChatRole.User:
                    asked.Add(new TextBlockParam { Text = message.Content ?? "" });
                    break;
                case ChatRole.Tool:
                    asked.Add(new ToolResultBlockParam { ToolUseID = message.ToolCallId ?? "", Content = message.Content ?? "" });
                    break;
                case ChatRole.Assistant:
                    if (asked.Count > 0)
                    {
                        yield return new UserMessageParam { Content = asked };
                        asked = [];
                    }
                    yield return new AssistantMessageParam { Content = Answered(message) };
                    break;
                default:
                    throw new UnreachableException($"The role {message.Role} has no Claude message: add it here.");
            }
        }
        if (asked.Count > 0)
        {
            yield return new UserMessageParam { Content = asked };
        }
    }

    private static List<ContentBlockParam> Answered(ChatMessage message)
    {
        if (message.Native is { } native)
        {
            return native.Deserialize<List<ContentBlockParam>>() ?? [];
        }
        List<ContentBlockParam> blocks = message.Content is { Length: > 0 } text ? [new TextBlockParam { Text = text }] : [];
        foreach (var call in message.ToolCalls ?? [])
        {
            blocks.Add(
                new ToolUseBlockParam
                {
                    ID = call.Id,
                    Name = call.Function.Name,
                    Input = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(call.Function.Arguments) ?? [],
                }
            );
        }
        return blocks;
    }

    private static List<ContentBlockParam> Params(IEnumerable<ContentBlock> content) =>
        [
            .. content.Select(block =>
                JsonSerializer.Deserialize<ContentBlockParam>(JsonSerializer.Serialize(block)) ?? throw new JsonException("an empty block")
            ),
        ];

    private static ChatMessage Message(IReadOnlyList<ContentBlock> content)
    {
        var texts = content.Select(block => block.TryPickText(out var text) ? text.Text : null).OfType<string>().ToList();
        List<ToolCall> calls =
        [
            .. content
                .Select(block => block.TryPickToolUse(out var use) ? use : null)
                .OfType<ToolUseBlock>()
                .Select(use => new ToolCall(use.ID, "function", new ToolFunction(use.Name, JsonSerializer.Serialize(use.Input)))),
        ];
        return new ChatMessage(ChatRole.Assistant, texts.Count == 0 ? null : string.Concat(texts), calls.Count == 0 ? null : calls)
        {
            Native = JsonSerializer.SerializeToElement(content),
        };
    }

    private static FinishReason FinishOf(StopReason? reason) =>
        reason switch
        {
            StopReason.ToolUse => FinishReason.ToolCalls,
            StopReason.MaxTokens or StopReason.ModelContextWindowExceeded => FinishReason.Length,
            StopReason.Refusal => FinishReason.ContentFilter,
            StopReason.EndTurn or StopReason.StopSequence or StopReason.PauseTurn or null => FinishReason.Stop,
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
