using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Knowledge;
using Suwstocks.Ontology.Thesis;

namespace Suwstocks.Ontology.Threads;

public sealed class OpenThread : ActionDefinition<OpenThreadInput>
{
    public override ActionName Name => ActionName.OpenThread;

    public override string Description =>
        "Opens a thread: one story of a company followed over time, which belongs to one assumption (its id) or, without an assumption, "
        + "to the waiting thesis proposal its outside-thesis verdict made (refused when that proposal is no longer waiting). It starts with one event that already has a verdict other than noise for that assumption (outside-thesis "
        + "without one), a short title of the story and a one-sentence summary of what happened, both in English; the thread then reaches the "
        + "owner's reading list. An event of a story that already has a thread extends that thread instead (extend-thread).";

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
        var proposal = input.Assumption is null ? await ThreadStore.WaitingProposalOfAsync(scope, @event.Id, cancellationToken) : null;
        if (input.Assumption is null && proposal is null)
        {
            return Refuse(ActionRefusal.ProposalUnknown);
        }
        var thread = await ThreadStore.OpenAsync(scope, @event.Company, input.Assumption, proposal, title, cancellationToken);
        var entry = await ThreadStore.AddEventAsync(scope, thread, @event.Id, summary, cancellationToken);
        return Done(@event.Company, new JournalSubject(JournalSubjectKind.ThreadEntry, entry));
    }
}
