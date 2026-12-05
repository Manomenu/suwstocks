using Suwstocks.Twins.OpenRouter;

namespace Suwstocks.Twins.Tests.OpenRouter;

internal sealed record OpenRouterTarget(Uri BaseAddress, string Key, string Model, Action<ModelTurn> Prepare);
