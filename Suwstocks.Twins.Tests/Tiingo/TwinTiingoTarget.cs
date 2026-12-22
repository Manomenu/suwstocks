using Suwstocks.Twins.Api;

namespace Suwstocks.Twins.Tests.Tiingo;

public sealed class TwinTiingoTarget : IAsyncDisposable
{
    private readonly RunningTwin twin = RunningTwin.Start([]);

    internal TiingoTarget Target => new(twin.TiingoBaseAddress, "conformance-token", "AAPL");

    public ValueTask DisposeAsync() => twin.DisposeAsync();
}
