using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Knowledge;
using Suwstocks.Ontology.Thesis;

namespace Suwstocks.Ontology.Threads;

public sealed class ExtendThread : ActionDefinition<ExtendThreadInput>
{
    public override ActionName Name => ActionName.ExtendThread;

    public override string Description =>
        "Adds a new event of the same story to an open thread, with a one-sentence summary in English of what changed since the last event. "
        + "The event needs a verdict other than noise for the thread's assumption (outside-thesis for a thread outside the thesis). The "
        + "thread comes back to the owner's reading list as unread. A closed thread is not extended: a story closed as noise stays closed. "
        + "A thread outside the thesis has one thesis proposal: when the new event changes what that assumption should say, send the "
        + "proposal again, reworded (proposal: the new draft), and it replaces the waiting one, keeping the events it follows from; "
        + "it is refused once the owner has decided the proposal. A thread of an assumption proposes the assumption's new state (state) "
        + "when this event moves where the assumption stands; a waiting state proposal of the thread is reworded instead of adding a second, and withdrawn when the new state is the one the assumption already has, "
        + "and the state changes only when the owner accepts it.";

    public override IReadOnlySet<Actor> Actors => AllowedActors.Agents;

    internal override async Task<ActionOutcome<ActionEffect>> RunAsync(
        ExtendThreadInput input,
        ActionScope scope,
        CancellationToken cancellationToken
    )
    {
        if (await ThreadStore.ThreadForChangeAsync(scope, input.Thread, cancellationToken) is not { } thread)
        {
            return Refuse(ActionRefusal.ThreadUnknown);
        }
        if (thread.ClosedAs is not null)
        {
            return Refuse(ActionRefusal.ThreadClosed);
        }
        if (
            await EventStore.FindForChangeAsync(scope, input.Event, cancellationToken) is not { } @event
            || @event.Company != thread.Company
        )
        {
            return Refuse(ActionRefusal.EventUnknown);
        }
        if (AssumptionRules.Trimmed(input.Summary) is not { } summary)
        {
            return Refuse(ActionRefusal.ThreadIncomplete);
        }
        if (await ThreadStore.CannotFollowAsync(scope, @event.Id, thread.Assumption, cancellationToken) is { } refusal)
        {
            return Refuse(refusal);
        }
        if (input.Proposal is { } draft)
        {
            if (thread.Assumption is not null || thread.Proposal is not { } proposal)
            {
                return Refuse(ActionRefusal.ThreadIncomplete);
            }
            if (await ThesisStore.WaitingForChangeAsync(scope, proposal, cancellationToken) is not { } waiting)
            {
                return Refuse(ActionRefusal.ProposalUnknown);
            }
            var events = waiting.Edit.Assumptions.SelectMany(one => one.Events).Append(@event.Id).Distinct();
            var planned = await ThesisEditor.PlanAsync(
                scope,
                new ThesisChangeInput(
                    thread.Company,
                    Assumptions: [new AssumptionChange(AssumptionChangeKind.Add, Draft: draft, Events: [.. events])],
                    Reason: input.Reason
                ),
                proposed: true,
                cancellationToken
            );
            if (planned.IsRefused(out var edit, out var reason))
            {
                return Refuse(reason);
            }
            await ThesisStore.ReviseAsync(scope, proposal, edit.Shown, cancellationToken);
        }
        if (input.State is { } state)
        {
            if (thread.Assumption is not { } assumption || input.Proposal is not null)
            {
                return Refuse(ActionRefusal.ThreadIncomplete);
            }
            var (proposed, refused) = await StateProposals.ProposeAsync(
                scope,
                thread.Company,
                assumption,
                state,
                @event.Id,
                thread.Proposal,
                cancellationToken
            );
            if (refused is { } stateRefusal)
            {
                return Refuse(stateRefusal);
            }
            if (proposed is { } pinned && pinned != thread.Proposal)
            {
                await ThreadStore.PinProposalAsync(scope, thread.Id, pinned, cancellationToken);
            }
        }
        var entry = await ThreadStore.AddEventAsync(scope, thread.Id, @event.Id, summary, cancellationToken);
        return Done(thread.Company, new JournalSubject(JournalSubjectKind.ThreadEntry, entry));
    }
}
