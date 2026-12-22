using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Companies;

public sealed record ResearchCompanyInput(string Ticker, BudgetProfile? Budget = null, string? Reason = null) : IActionInput;
