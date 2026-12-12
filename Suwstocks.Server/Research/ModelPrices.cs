using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;

namespace Suwstocks.Server.Research;

internal sealed partial class ModelPrices(
    IHttpClientFactory clients,
    IOptions<AnthropicOptions> options,
    TimeProvider clock,
    ILogger<ModelPrices> logger
) : IDisposable
{
    public const string Client = "prices";

    private static readonly TimeSpan Kept = TimeSpan.FromHours(1);

    private readonly SemaphoreSlim reading = new(1, 1);
    private ReadPrice? last;

    public async Task<ModelPrice?> PriceAsync(CancellationToken cancellationToken)
    {
        if (last is { } kept && clock.GetUtcNow() - kept.ReadAt < Kept)
        {
            return kept.Price;
        }
        await reading.WaitAsync(cancellationToken);
        try
        {
            if (last is { } fresh && clock.GetUtcNow() - fresh.ReadAt < Kept)
            {
                return fresh.Price;
            }
            if (await ReadAsync(cancellationToken) is { } read)
            {
                last = new ReadPrice(read, clock.GetUtcNow());
                return read;
            }
            return last?.Price;
        }
        finally
        {
            reading.Release();
        }
    }

    private async Task<ModelPrice?> ReadAsync(CancellationToken cancellationToken)
    {
        try
        {
            var listed = await clients.CreateClient(Client).GetFromJsonAsync<ListedModels>(options.Value.PricesUrl, cancellationToken);
            var pricing = listed?.Data.FirstOrDefault(model => model.Id == options.Value.Chosen.PricedAs)?.Pricing;
            if (pricing is null)
            {
                LogNotListed(options.Value.Chosen.PricedAs);
                return null;
            }
            return new ModelPrice(
                Number(pricing.Prompt),
                Number(pricing.InputCacheWrite),
                Number(pricing.InputCacheRead),
                Number(pricing.Completion),
                Number(pricing.WebSearch)
            );
        }
        catch (Exception error)
            when (error is HttpRequestException or JsonException or FormatException or OperationCanceledException
                && !cancellationToken.IsCancellationRequested
            )
        {
            LogUnread(error.GetType().Name);
            return null;
        }
    }

    public void Dispose() => reading.Dispose();

    private static decimal Number(string? price) =>
        decimal.Parse(price ?? throw new FormatException("a price is missing"), NumberStyles.Float, CultureInfo.InvariantCulture);

    private sealed record ReadPrice(ModelPrice Price, DateTimeOffset ReadAt);

    private sealed record ListedModels(IReadOnlyList<ListedModel> Data);

    private sealed record ListedModel(string Id, ListedPricing? Pricing);

    private sealed record ListedPricing(
        string? Prompt,
        string? Completion,
        [property: JsonPropertyName("web_search")] string? WebSearch,
        [property: JsonPropertyName("input_cache_read")] string? InputCacheRead,
        [property: JsonPropertyName("input_cache_write")] string? InputCacheWrite
    );

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "The price list does not list {Model}: fix PricedAs of the model under Anthropic:Models"
    )]
    private partial void LogNotListed(string model);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The price list did not answer: {Kind}; the last prices read stay")]
    private partial void LogUnread(string kind);
}
