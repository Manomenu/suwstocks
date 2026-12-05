using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Companies;

public sealed record StartFollowingCompanyInput(string Ticker, string? Name = null, string? Reason = null) : IActionInput;
