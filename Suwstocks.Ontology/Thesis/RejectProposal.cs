using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Thesis;

public sealed class RejectProposal : ActionDefinition<ProposalDecisionInput>
{
    public override ActionName Name => ActionName.RejectProposal;

    public override string Description =>
        "Rejects a waiting thesis proposal on the owner's word: the thesis stays as it is and the proposal stays in the thesis history as rejected.";

    public override IReadOnlySet<Actor> Actors => AllowedActors.Owner;

    internal override async Task<ActionOutcome<ActionEffect>> RunAsync(
        ProposalDecisionInput input,
        ActionScope scope,
        CancellationToken cancellationToken
    )
    {
        if (await ThesisStore.WaitingForChangeAsync(scope, input.Proposal, cancellationToken) is not var (company, edit))
        {
            return Refuse(ActionRefusal.ProposalUnknown);
        }
        await ThesisStore.DecideAsync(scope, input.Proposal, ProposalStatus.Rejected, edit, cancellationToken);
        return Done(company, new JournalSubject(JournalSubjectKind.ThesisChange, input.Proposal));
    }
}
