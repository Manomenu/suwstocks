using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Thesis;

public sealed record ProposalDecisionInput(long Proposal, string? Reason = null) : IActionInput;
