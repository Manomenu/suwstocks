namespace Suwstocks.Ontology.Companies;

public static class ResearchBudget
{
    public static IReadOnlyList<BudgetOption> Options { get; } =
    [.. Enum.GetValues<BudgetProfile>().Select(profile => new BudgetOption(profile, First(profile), Daily(profile)))];

    public static decimal First(BudgetProfile profile) =>
        profile switch
        {
            BudgetProfile.Light => 0.05m,
            BudgetProfile.Recommended => 0.30m,
            BudgetProfile.Extended => 1.00m,
            _ => throw new ArgumentOutOfRangeException(nameof(profile), profile, "A budget profile has its amount here."),
        };

    public static decimal Daily(BudgetProfile profile) =>
        profile switch
        {
            BudgetProfile.Light => 0.01m,
            BudgetProfile.Recommended => 0.05m,
            BudgetProfile.Extended => 0.20m,
            _ => throw new ArgumentOutOfRangeException(nameof(profile), profile, "A budget profile has its amount here."),
        };
}
