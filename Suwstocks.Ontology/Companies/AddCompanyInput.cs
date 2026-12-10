using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Companies;

public sealed record AddCompanyInput(string Ticker, BudgetProfile? Budget = null, string? Reason = null) : IActionInput;
