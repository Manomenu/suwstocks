using Suwstocks.Twins.Api;

namespace Suwstocks.Twins.Tests.Perplexity;

public sealed class TwinPerplexityTarget : IAsyncDisposable
{
    private const string Key = "conformance-key";

    private readonly RunningTwin twin = RunningTwin.Start([$"--Perplexity:ApiKey={Key}"]);

    internal PerplexityTarget Target => new(twin.PerplexityBaseAddress, Key);

    public ValueTask DisposeAsync() => twin.DisposeAsync();
}
