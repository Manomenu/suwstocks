using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Thesis;

namespace Suwstocks.Ontology.Threads;

internal static class StateProposals
{
    internal static async Task<(long? Proposal, ActionRefusal? Refusal)> ProposeAsync(
        ActionScope scope,
        string company,
        long assumption,
        AssumptionState state,
        long @event,
        long? pinned,
        CancellationToken cancellationToken
    )
    {
        if (await ThesisStore.AssumptionForChangeAsync(scope, assumption, cancellationToken) is not { } target || target.Company != company)
        {
            return (null, ActionRefusal.AssumptionUnknown);
        }
        if (target.CurrentState == state)
        {
            return (null, ActionRefusal.StateUnchanged);
        }
        if (pinned is { } id && await ThesisStore.WaitingForChangeAsync(scope, id, cancellationToken) is { Edit.State: { } waiting })
        {
            var reworded = waiting with { State = state, Events = [.. waiting.Events.Append(@event).Distinct()] };
            await ThesisStore.ReviseAsync(scope, id, Edit(reworded), cancellationToken);
            return (id, null);
        }
        var proposal = await ThesisStore.AddChangeAsync(
            scope,
            company,
            Edit(new StateEdit(target.Id, target.Claim, state, [@event])),
            ProposalStatus.Waiting,
            cancellationToken
        );
        return (proposal, null);
    }

    private static ThesisEdit Edit(StateEdit state) => new(Sentence: null, MarketBlind: null, Assumptions: [], state);
}
