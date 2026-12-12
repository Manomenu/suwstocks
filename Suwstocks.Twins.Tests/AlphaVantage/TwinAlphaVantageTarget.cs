using Suwstocks.Twins.Api;

namespace Suwstocks.Twins.Tests.AlphaVantage;

public sealed class TwinAlphaVantageTarget : IAsyncDisposable
{
    private readonly RunningTwin twin = RunningTwin.Start([]);

    internal AlphaVantageTarget Target => new(twin.AlphaVantageBaseAddress, "conformance-key", "HLVD", "2026Q3");

    public ValueTask DisposeAsync() => twin.DisposeAsync();
}
