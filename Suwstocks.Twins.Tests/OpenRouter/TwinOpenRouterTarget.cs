using Suwstocks.Twins.Api;
using Suwstocks.Twins.OpenRouter;

namespace Suwstocks.Twins.Tests.OpenRouter;

public sealed class TwinOpenRouterTarget : IAsyncDisposable
{
    private const string Key = "conformance-key";
    private const string Model = "deepseek/deepseek-v4-flash";

    private readonly RunningTwin twin;

    public TwinOpenRouterTarget()
    {
        twin = RunningTwin.Start(new OpenRouterState(Key, [Model]));
        Target = new OpenRouterTarget(twin.OpenRouterBaseAddress, Key, Model, turn => twin.OpenRouter.Script(turn));
    }

    internal OpenRouterTarget Target { get; }

    public ValueTask DisposeAsync() => twin.DisposeAsync();
}
