using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;

namespace Suwstocks.Server.Research;

internal sealed partial class OpenRouterClient(HttpClient http, IOptions<OpenRouterOptions> options, ILogger<OpenRouterClient> logger)
{
    private const int MaxLoggedBody = 500;

    private const string WebPlugin = "web";
    private const string SearchEngine = "exa";

    private static readonly JsonSerializerOptions Wire = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower) },
    };

    public async Task<ServiceReply<ModelReply, ModelFailure>> CompleteAsync(
        IReadOnlyList<ChatMessage> messages,
        IReadOnlyList<ChatTool> tools,
        string? forcedTool,
        int maxReplyTokens,
        CancellationToken cancellationToken
    )
    {
        return await SendAsync(
            new ChatRequest(
                options.Value.Model,
                messages,
                tools.Count == 0 ? null : tools,
                forcedTool is null ? null : new ToolChoice("function", new ToolChoiceFunction(forcedTool)),
                maxReplyTokens,
                options.Value.MaxPrice?.Preferences
            ),
            cancellationToken
        );
    }

    private async Task<ServiceReply<ModelReply, ModelFailure>> SendAsync(ChatRequest chat, CancellationToken cancellationToken)
    {
        if (options.Value.ApiKey.Length == 0)
        {
            LogNoKey();
            return ServiceReply<ModelReply, ModelFailure>.Of(ModelFailure.NotConfigured);
        }
        using var request = new HttpRequestMessage(HttpMethod.Post, "chat/completions")
        {
            Content = JsonContent.Create(chat, options: Wire),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.Value.ApiKey);
        try
        {
            using var response = await http.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadAsStringAsync(cancellationToken);
                LogStatus((int)response.StatusCode, body[..Math.Min(body.Length, MaxLoggedBody)]);
                return ServiceReply<ModelReply, ModelFailure>.Of(FailureOf((int)response.StatusCode));
            }
            return Interpret(await response.Content.ReadFromJsonAsync<ChatCompletion>(Wire, cancellationToken));
        }
        catch (Exception error)
            when (error is HttpRequestException or JsonException or OperationCanceledException && !cancellationToken.IsCancellationRequested
            )
        {
            LogNoAnswer(error.GetType().Name);
            return ServiceReply<ModelReply, ModelFailure>.Of(ModelFailure.Unavailable);
        }
    }

    public async Task<ServiceReply<WebSearchFound, ModelFailure>> SearchAsync(
        string query,
        int results,
        int replyTokens,
        CancellationToken cancellationToken
    )
    {
        var reply = await SendAsync(
            new ChatRequest(
                options.Value.Model,
                [ChatMessage.User(query)],
                null,
                null,
                replyTokens,
                options.Value.MaxPrice?.Preferences,
                [new ChatPlugin(WebPlugin, SearchEngine, results)]
            ),
            cancellationToken
        );
        return reply.Match(
            found =>
                ServiceReply<WebSearchFound, ModelFailure>.Of(
                    new WebSearchFound(
                        [
                            .. (found.Message.Annotations ?? [])
                                .Select(annotation => annotation.UrlCitation)
                                .OfType<FoundPage>()
                                .Where(page => page.Url is { Length: > 0 }),
                        ],
                        found.Usage
                    )
                ),
            ServiceReply<WebSearchFound, ModelFailure>.Of
        );
    }

    public async Task<ServiceReply<ModelPrice, ModelFailure>> PriceAsync(CancellationToken cancellationToken)
    {
        if (options.Value.ApiKey.Length == 0)
        {
            LogNoKey();
            return ServiceReply<ModelPrice, ModelFailure>.Of(ModelFailure.NotConfigured);
        }
        using var request = new HttpRequestMessage(HttpMethod.Get, $"models/{options.Value.Model}/endpoints");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.Value.ApiKey);
        try
        {
            using var response = await http.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                LogNoPrice($"HTTP {(int)response.StatusCode}");
                return ServiceReply<ModelPrice, ModelFailure>.Of(FailureOf((int)response.StatusCode));
            }
            using var document = await JsonDocument.ParseAsync(
                await response.Content.ReadAsStreamAsync(cancellationToken),
                cancellationToken: cancellationToken
            );
            var prices = Prices(document.RootElement);
            if (prices.Count == 0)
            {
                LogNoPrice("no endpoint with a prompt and a completion price");
                return ServiceReply<ModelPrice, ModelFailure>.Of(ModelFailure.Unavailable);
            }
            var admitted = prices.Where(price => options.Value.MaxPrice?.Admits(price) ?? true).ToList();
            if (admitted.Count == 0)
            {
                LogNoPrice("no endpoint within the configured maximum price");
                return ServiceReply<ModelPrice, ModelFailure>.Of(ModelFailure.TooExpensive);
            }
            return ServiceReply<ModelPrice, ModelFailure>.Of(
                new ModelPrice(admitted.Max(price => price.Prompt), admitted.Max(price => price.Completion))
            );
        }
        catch (Exception error)
            when (error is HttpRequestException or JsonException or OperationCanceledException && !cancellationToken.IsCancellationRequested
            )
        {
            LogNoPrice(error.GetType().Name);
            return ServiceReply<ModelPrice, ModelFailure>.Of(ModelFailure.Unavailable);
        }
    }

    private static List<ModelPrice> Prices(JsonElement root)
    {
        if (
            !root.TryGetProperty("data", out var data)
            || !data.TryGetProperty("endpoints", out var endpoints)
            || endpoints.ValueKind != JsonValueKind.Array
        )
        {
            return [];
        }
        return
        [
            .. endpoints
                .EnumerateArray()
                .Select(endpoint => endpoint.TryGetProperty("pricing", out var pricing) ? pricing : default)
                .Select(pricing => new ModelPrice(PriceOf(pricing, "prompt"), PriceOf(pricing, "completion")))
                .Where(price => price is { Prompt: > 0, Completion: > 0 }),
        ];
    }

    private static decimal PriceOf(JsonElement pricing, string name) =>
        pricing.ValueKind == JsonValueKind.Object
        && pricing.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.String
        && decimal.TryParse(value.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var price)
            ? price
            : 0;

    private static ModelFailure FailureOf(int status) =>
        status switch
        {
            StatusCodes.Status401Unauthorized => ModelFailure.NotConfigured,
            StatusCodes.Status402PaymentRequired => ModelFailure.OutOfCredits,
            StatusCodes.Status429TooManyRequests => ModelFailure.RateLimited,
            StatusCodes.Status400BadRequest
            or StatusCodes.Status403Forbidden
            or StatusCodes.Status404NotFound
            or StatusCodes.Status413PayloadTooLarge
            or StatusCodes.Status422UnprocessableEntity => ModelFailure.Rejected,
            _ => ModelFailure.Unavailable,
        };

    private static FinishReason? FinishOf(string? reason) =>
        reason switch
        {
            "stop" => FinishReason.Stop,
            "tool_calls" => FinishReason.ToolCalls,
            "length" => FinishReason.Length,
            "content_filter" => FinishReason.ContentFilter,
            _ => null,
        };

    private static string ProblemOf(ChatCompletion? completion) =>
        completion?.Error?.Message
        ?? (completion?.Choices is [var choice, ..] ? choice.Error?.Message ?? $"finish reason {choice.FinishReason}" : "no choice");

    private ServiceReply<ModelReply, ModelFailure> Interpret(ChatCompletion? completion)
    {
        if (
            completion is { Error: null, Choices: [{ Message: { } message, Error: null } choice, ..] }
            && FinishOf(choice.FinishReason) is { } finish
        )
        {
            return ServiceReply<ModelReply, ModelFailure>.Of(
                new ModelReply(message, finish, completion.Usage ?? new TokenUsage(0, 0, 0, null))
            );
        }
        LogFailedGeneration(ProblemOf(completion));
        return ServiceReply<ModelReply, ModelFailure>.Of(ModelFailure.Unavailable);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "OpenRouter gave no price of the model: {Problem}")]
    private partial void LogNoPrice(string problem);

    [LoggerMessage(Level = LogLevel.Warning, Message = "OpenRouter has no API key: set OpenRouter__ApiKey in .env")]
    private partial void LogNoKey();

    [LoggerMessage(Level = LogLevel.Warning, Message = "OpenRouter answered chat/completions with HTTP {Status}: {Error}")]
    private partial void LogStatus(int status, string error);

    [LoggerMessage(Level = LogLevel.Warning, Message = "OpenRouter's model failed to answer: {Error}")]
    private partial void LogFailedGeneration(string error);

    [LoggerMessage(Level = LogLevel.Warning, Message = "OpenRouter did not answer chat/completions: {Kind}")]
    private partial void LogNoAnswer(string kind);
}
