using Suwstocks.Twins.Api;

namespace Suwstocks.Twins.Tests.Finnhub;

public sealed class TwinFinnhubTarget : IAsyncDisposable
{
    private readonly RunningTwin twin = RunningTwin.Start([]);

    internal FinnhubTarget Target => new(twin.FinnhubBaseAddress, "conformance-token", "HLVD");

    public ValueTask DisposeAsync() => twin.DisposeAsync();
}
