using Suwstocks.Twins.Api;

namespace Suwstocks.Twins.Tests.Parallel;

public sealed class TwinParallelTarget : IAsyncDisposable
{
    private const string Key = "conformance-key";

    private readonly RunningTwin twin = RunningTwin.Start([$"--Parallel:ApiKey={Key}"]);

    internal ParallelTarget Target => new(twin.ParallelBaseAddress, Key);

    public ValueTask DisposeAsync() => twin.DisposeAsync();
}
