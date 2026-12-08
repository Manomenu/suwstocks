namespace Suwstocks.Ontology.Companies;

public static class ResearchBudget
{
    public static IReadOnlyList<BudgetOption> Options { get; } =
    [.. Enum.GetValues<BudgetProfile>().Select(profile => new BudgetOption(profile, First(profile), Daily(profile)))];

    public static decimal First(BudgetProfile profile) =>
        profile switch
        {
            BudgetProfile.Light => 0.02m,
            BudgetProfile.Recommended => 0.05m,
            BudgetProfile.Extended => 0.15m,
            _ => throw new ArgumentOutOfRangeException(nameof(profile), profile, "A budget profile has its amount here."),
        };

    public static decimal Daily(BudgetProfile profile) =>
        profile switch
        {
            BudgetProfile.Light => 0.005m,
            BudgetProfile.Recommended => 0.02m,
            BudgetProfile.Extended => 0.05m,
            _ => throw new ArgumentOutOfRangeException(nameof(profile), profile, "A budget profile has its amount here."),
        };
}
