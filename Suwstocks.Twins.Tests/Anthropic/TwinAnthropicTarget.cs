using Suwstocks.Twins.Anthropic;
using Suwstocks.Twins.Api;

namespace Suwstocks.Twins.Tests.Anthropic;

public sealed class TwinAnthropicTarget : IAsyncDisposable
{
    private const string Key = "conformance-key";
    private const string Model = "claude-opus-5-5";

    private readonly RunningTwin twin;

    public TwinAnthropicTarget()
    {
        twin = RunningTwin.Start([], anthropic: new AnthropicState(Key, [Model]));
        Target = new AnthropicTarget(twin.AnthropicBaseAddress, Key, Model, turn => twin.Anthropic.Script(turn));
    }

    internal AnthropicTarget Target { get; }

    public ValueTask DisposeAsync() => twin.DisposeAsync();
}
