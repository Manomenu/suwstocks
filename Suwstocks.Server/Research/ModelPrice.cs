namespace Suwstocks.Server.Research;

internal sealed record ModelPrice(decimal Prompt, decimal Completion)
{
    public decimal Of(long promptTokens, long completionTokens) => (promptTokens * Prompt) + (completionTokens * Completion);
}
