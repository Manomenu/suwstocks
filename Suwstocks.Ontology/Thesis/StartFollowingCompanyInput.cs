using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Thesis;

public sealed record StartFollowingCompanyInput(string Ticker, string? Reason = null) : IActionInput;
