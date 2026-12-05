using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Companies;

public sealed record StopFollowingCompanyInput(string Ticker, string? Reason = null) : IActionInput;
