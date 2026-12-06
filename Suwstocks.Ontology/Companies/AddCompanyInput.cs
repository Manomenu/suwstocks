using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Companies;

public sealed record AddCompanyInput(string Ticker, string? Reason = null) : IActionInput;
