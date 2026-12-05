using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Knowledge;
using Suwstocks.Ontology.Thesis;

namespace Suwstocks.Ontology.Threads;

public sealed class ExtendThread : ActionDefinition<ExtendThreadInput>
{
    public override ActionName Name => ActionName.ExtendThread;

    public override string Description =>
        "Adds a new event of the same story to an open thread, with a one-sentence summary in Polish of what changed since the last event. "
        + "The event needs a verdict other than noise for the thread's assumption (outside-thesis for a thread outside the thesis). The "
        + "thread comes back to the owner's reading list as unread. A closed thread is not extended: a story closed as noise stays closed.";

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
        var verdict = await ThreadStore.CurrentVerdictAsync(scope, @event.Id, thread.Assumption, cancellationToken);
        if (verdict is null || KebabCase.Parse<VerdictKind>(verdict) == VerdictKind.Noise)
        {
            return Refuse(ActionRefusal.VerdictMissing);
        }
        if (await ThreadStore.FollowedAsync(scope, @event.Id, thread.Assumption, cancellationToken))
        {
            return Refuse(ActionRefusal.EventInThread);
        }
        var entry = await ThreadStore.AddEventAsync(scope, thread.Id, @event.Id, summary, cancellationToken);
        return Done(thread.Company, new JournalSubject(JournalSubjectKind.ThreadEntry, entry));
    }
}
