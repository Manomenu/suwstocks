using System.ComponentModel.DataAnnotations;
using Suwstocks.Ontology.Companies;

namespace Suwstocks.Server.Research;

internal sealed class ResearchOptions
{
    [Range(1000, 200_000)]
    public int MaxCharactersPerRead { get; init; } = 100_000;

    [Range(1, 365)]
    public int BackDays { get; init; } = 365;

    public int ReadLength(int? asked) => Math.Clamp(asked ?? MaxCharactersPerRead, 1, MaxCharactersPerRead);

    public ResearchModel Model { get; init; } = ResearchModel.OpenRouter;

    public SearchEngine Search { get; init; } = SearchEngine.Parallel;

    public Dictionary<ResearchModel, Dictionary<BudgetProfile, BudgetAmounts>> Budgets { get; init; } = [];

    public IReadOnlyList<BudgetOption> BudgetOptions(string model) =>
        [
            .. Enum.GetValues<BudgetProfile>()
                .Select(profile => new BudgetOption(profile, First(profile), Daily(profile), model, Thinking(profile))),
        ];

    public bool EveryBudgetSet =>
        Budgets.TryGetValue(Model, out var set)
        && Enum.GetValues<BudgetProfile>()
            .All(profile => set.TryGetValue(profile, out var amounts) && amounts is { First: > 0, Daily: > 0 });

    public decimal First(BudgetProfile profile) => Budgets[Model][profile].First;

    public decimal Daily(BudgetProfile profile) => Budgets[Model][profile].Daily;

    public ModelThinking Thinking(BudgetProfile profile) => Budgets[Model][profile].Thinking;
}
