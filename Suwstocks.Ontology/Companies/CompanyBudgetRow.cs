using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Companies;

public sealed record CompanyBudgetRow(string ResearchBudget, string DailyBudget)
{
    internal CompanyBudget ToBudget() => new(KebabCase.Parse<BudgetProfile>(ResearchBudget), KebabCase.Parse<BudgetProfile>(DailyBudget));
}
