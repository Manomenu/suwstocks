using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Thesis;

public sealed class AcceptProposal : ActionDefinition<ProposalDecisionInput>
{
    public override ActionName Name => ActionName.AcceptProposal;

    public override string Description =>
        "Accepts a waiting thesis proposal on the owner's word, with his reason (reason): his own words when he gives them, otherwise the proposal's justification as he saw it. Its change becomes the company's thesis, the first accepted thesis starts the company's research, which looks back over the last days the settings name, "
        + "and a thread that belonged to the proposal moves to the assumption it added. A proposal of an assumption's new state changes that state "
        + "(change-assumption-state, with the latest event it follows from), and every other waiting proposal of the same state for that assumption "
        + "is accepted with it. "
        + "Refused when the thesis has changed so that the proposal no longer fits; reject it then.";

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
        if (edit.State is { } state)
        {
            return await AcceptStateAsync(input, scope, company, edit, state, cancellationToken);
        }
        if (
            (await ThesisEditor.PlanAsync(scope, ThesisEditor.InputOf(company, edit), proposed: false, cancellationToken)).IsRefused(
                out var planned,
                out var reason
            )
        )
        {
            return Refuse(reason);
        }
        var applied = await ThesisEditor.ApplyAsync(scope, company, planned, cancellationToken);
        await ThesisStore.DecideAsync(scope, input.Proposal, ProposalStatus.Accepted, applied, cancellationToken);
        foreach (var added in applied.Assumptions.Where(one => one.Change == AssumptionChangeKind.Add))
        {
            if (added.Assumption is { } assumption)
            {
                await ThesisStore.MoveProposalThreadsAsync(scope, input.Proposal, assumption, added.Events, cancellationToken);
            }
        }
        return Done(company, new JournalSubject(JournalSubjectKind.ThesisChange, input.Proposal));
    }

    private static async Task<ActionOutcome<ActionEffect>> AcceptStateAsync(
        ProposalDecisionInput input,
        ActionScope scope,
        string company,
        ThesisEdit edit,
        StateEdit state,
        CancellationToken cancellationToken
    )
    {
        var changed = await new ChangeAssumptionState().RunAlongAsync(
            new ChangeAssumptionStateInput(state.Assumption, state.State, state.Events.Count > 0 ? state.Events[^1] : null, input.Reason),
            scope,
            cancellationToken
        );
        if (changed.IsRefused(out _, out var refused) && refused != ActionRefusal.StateUnchanged)
        {
            return Refuse(refused);
        }
        await ThesisStore.DecideAsync(scope, input.Proposal, ProposalStatus.Accepted, edit, cancellationToken);
        await ThesisStore.AcceptSameStateAsync(scope, state, cancellationToken);
        return Done(company, new JournalSubject(JournalSubjectKind.ThesisChange, input.Proposal));
    }
}
