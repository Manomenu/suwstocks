using System.ComponentModel.DataAnnotations;
using Suwstocks.Ontology.Companies;

namespace Suwstocks.Server.Research;

internal sealed class ResearchOptions
{
    [Range(1000, 200_000)]
    public int MaxCharactersPerRead { get; init; } = 12_000;

    [Range(256, 32_768)]
    public int MaxReplyTokens { get; init; } = 4096;

    [Range(0.0001, 1)]
    public decimal SearchPrice { get; init; } = 0.007m;

    [Range(1, 10)]
    public int ResultsPerSearch { get; init; } = 5;

    [Range(64, 4096)]
    public int SearchReplyTokens { get; init; } = 512;

    [Range(1, 365)]
    public int BackDays { get; init; } = 90;

    public Dictionary<BudgetProfile, BudgetAmounts> Budgets { get; init; } = [];

    public IReadOnlyList<BudgetOption> BudgetOptions =>
        [.. Enum.GetValues<BudgetProfile>().Select(profile => new BudgetOption(profile, First(profile), Daily(profile)))];

    public bool EveryBudgetSet =>
        Enum.GetValues<BudgetProfile>()
            .All(profile => Budgets.TryGetValue(profile, out var amounts) && amounts is { First: > 0, Daily: > 0 });

    public decimal First(BudgetProfile profile) => Budgets[profile].First;

    public decimal Daily(BudgetProfile profile) => Budgets[profile].Daily;
}
