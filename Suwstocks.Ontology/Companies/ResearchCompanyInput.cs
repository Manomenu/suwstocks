using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Companies;

public sealed record ResearchCompanyInput(string Ticker, string? Reason = null) : IActionInput;
