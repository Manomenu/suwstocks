using Suwstocks.Twins.Api;

namespace Suwstocks.Twins.Tests.Sec;

public sealed class TwinSecTarget : IAsyncDisposable
{
    private readonly RunningTwin twin = RunningTwin.Start([]);

    internal SecTarget Target => new(twin.SecBaseAddress, twin.SecDataAddress, "Suwstocks conformance", "HLVD", 9000001);

    public ValueTask DisposeAsync() => twin.DisposeAsync();
}
