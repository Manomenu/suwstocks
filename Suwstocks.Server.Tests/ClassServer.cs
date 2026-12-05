namespace Suwstocks.Server.Tests;

public sealed class ClassServer : IAsyncDisposable
{
    internal TestApp App { get; } = new();

    public ValueTask DisposeAsync() => App.DisposeAsync();
}
