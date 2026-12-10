using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Companies;

public sealed record SetDailyBudgetInput(string Ticker, BudgetProfile Budget, string? Reason = null) : IActionInput;
