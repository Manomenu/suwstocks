using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Thesis;

public sealed class RejectProposal : ActionDefinition<ProposalDecisionInput>
{
    public override ActionName Name => ActionName.RejectProposal;

    public override string Description =>
        "Rejects a waiting thesis proposal on the owner's word, with his reason in one sentence (reason, required: the researcher reads it before it proposes again): the thesis stays as it is and the proposal stays in the thesis history as rejected, "
        + "and a thread that belonged to the proposal closes as noise (the owner can reopen it). A rejected proposal of an assumption's new state "
        + "leaves the state as it is and its thread open.";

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
        if (AssumptionRules.Trimmed(input.Reason) is null)
        {
            return Refuse(ActionRefusal.ReasonMissing);
        }
        await ThesisStore.DecideAsync(scope, input.Proposal, ProposalStatus.Rejected, edit, cancellationToken);
        if (edit.State is null)
        {
            await ThesisStore.CloseProposalThreadsAsync(scope, input.Proposal, cancellationToken);
        }
        return Done(company, new JournalSubject(JournalSubjectKind.ThesisChange, input.Proposal));
    }
}
