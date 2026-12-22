using Suwstocks.Twins.OpenRouter;

namespace Suwstocks.Twins.Tests.Anthropic;

internal sealed record AnthropicTarget(Uri BaseAddress, string Key, string Model, Action<ModelTurn> Prepare);
