using Suwstocks.Twins.Api;

namespace Suwstocks.Twins.Tests.Logos;

public sealed class TwinLogoTarget : IAsyncDisposable
{
    private readonly RunningTwin twin = RunningTwin.Start([]);

    internal LogoTarget Target => new(twin.LogoBaseAddress, "HLVD");

    public ValueTask DisposeAsync() => twin.DisposeAsync();
}
