using Suwstocks.Twins.Api;

namespace Suwstocks.Twins.Tests.French;

public sealed class TwinFrenchTarget : IAsyncDisposable
{
    private readonly RunningTwin twin = RunningTwin.Start([]);

    internal FrenchTarget Target => new(twin.FrenchBaseAddress);

    public ValueTask DisposeAsync() => twin.DisposeAsync();
}
