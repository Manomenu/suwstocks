using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Knowledge;
using Suwstocks.Ontology.Thesis;

namespace Suwstocks.Ontology.Threads;

public sealed class OpenThread : ActionDefinition<OpenThreadInput>
{
    public override ActionName Name => ActionName.OpenThread;

    public override string Description =>
        "Opens a thread: one story of a company followed over time, which belongs to one assumption (its id) or, without an assumption, "
        + "to the one thesis proposal the story calls for (proposal: the draft of the assumption to add, which waits for the owner). "
        + "When the event moves where its assumption stands, the thread proposes the assumption's new state (state), which waits for the owner "
        + "too: the state changes only when he accepts it. "
        + "It starts with one event that already has a verdict other than noise for that assumption (outside-thesis "
        + "without one), a short title of the story and a one-sentence summary of what happened, both in English; the thread then reaches the "
        + "owner's reading list. An event of a story that already has a thread extends that thread instead (extend-thread), "
        + "and a story outside the thesis never gets a second proposal: extend-thread refines the one it has.";

    public override IReadOnlySet<Actor> Actors => AllowedActors.Agents;

    internal override async Task<ActionOutcome<ActionEffect>> RunAsync(
        OpenThreadInput input,
        ActionScope scope,
        CancellationToken cancellationToken
    )
    {
        if (await EventStore.FindForChangeAsync(scope, input.Event, cancellationToken) is not { } @event)
        {
            return Refuse(ActionRefusal.EventUnknown);
        }
        if (AssumptionRules.Trimmed(input.Title) is not { } title || AssumptionRules.Trimmed(input.Summary) is not { } summary)
        {
            return Refuse(ActionRefusal.ThreadIncomplete);
        }
        if (await ThreadStore.CannotFollowAsync(scope, @event.Id, input.Assumption, cancellationToken) is { } refusal)
        {
            return Refuse(refusal);
        }
        if (input.Assumption.HasValue == (input.Proposal is not null))
        {
            return Refuse(ActionRefusal.ThreadIncomplete);
        }
        long? proposal = null;
        if (input.Proposal is { } draft)
        {
            var proposed = await new ProposeThesisChange().RunAlongAsync(
                new ThesisChangeInput(
                    @event.Company,
                    Assumptions: [new AssumptionChange(AssumptionChangeKind.Add, Draft: draft, Events: [@event.Id])],
                    Reason: input.Reason
                ),
                scope,
                cancellationToken
            );
            if (proposed.IsRefused(out var effect, out var refused))
            {
                return Refuse(refused);
            }
            proposal = effect.Subject?.Id;
        }
        if (input.State is { } state)
        {
            if (input.Assumption is not { } assumption)
            {
                return Refuse(ActionRefusal.ThreadIncomplete);
            }
            var (proposed, refused) = await StateProposals.ProposeAsync(
                scope,
                @event.Company,
                assumption,
                state,
                @event.Id,
                pinned: null,
                cancellationToken
            );
            if (refused is { } stateRefusal)
            {
                return Refuse(stateRefusal);
            }
            proposal = proposed;
        }
        var thread = await ThreadStore.OpenAsync(scope, @event.Company, input.Assumption, proposal, title, cancellationToken);
        var entry = await ThreadStore.AddEventAsync(scope, thread, @event.Id, summary, cancellationToken);
        return Done(@event.Company, new JournalSubject(JournalSubjectKind.ThreadEntry, entry));
    }
}
