using System.ComponentModel.DataAnnotations;

namespace Suwstocks.Server.Research;

internal sealed class ModelPriceCap
{
    private const decimal TokensPerMillion = 1_000_000m;

    [Range(0.000001, 1000)]
    public decimal PromptPerMillion { get; init; }

    [Range(0.000001, 1000)]
    public decimal CompletionPerMillion { get; init; }

    public bool Admits(ModelPrice price) =>
        price.Prompt * TokensPerMillion <= PromptPerMillion && price.Completion * TokensPerMillion <= CompletionPerMillion;

    public ProviderPreferences Preferences => new(new ProviderMaxPrice(PromptPerMillion, CompletionPerMillion));
}
