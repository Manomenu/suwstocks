using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Knowledge;

public sealed class MergeEvents : ActionDefinition<MergeEventsInput>
{
    public override ActionName Name => ActionName.MergeEvents;

    public override string Description =>
        "Merges two events of the same company that are one happening: the merged event keeps its id, points at the one it was merged into, and its sources move there.";

    public override IReadOnlySet<Actor> Actors => AllowedActors.OwnerAndAgents;

    internal override async Task<ActionOutcome<ActionEffect>> RunAsync(
        MergeEventsInput input,
        ActionScope scope,
        CancellationToken cancellationToken
    )
    {
        if (input.Event == input.Merged)
        {
            return Refuse(ActionRefusal.MergeInvalid);
        }
        var first = await EventStore.FindForChangeAsync(scope, Math.Min(input.Event, input.Merged), cancellationToken);
        var second = await EventStore.FindForChangeAsync(scope, Math.Max(input.Event, input.Merged), cancellationToken);
        if (first is null || second is null)
        {
            return Refuse(ActionRefusal.EventUnknown);
        }
        if (first.Company != second.Company)
        {
            return Refuse(ActionRefusal.MergeInvalid);
        }
        var sources = await EventStore.SourcesOfAsync(scope, input.Merged, cancellationToken);
        await EventStore.MoveSourcesAsync(scope, input.Merged, input.Event, sources, cancellationToken);
        await EventStore.MergeAsync(scope, input.Merged, input.Event, cancellationToken);
        return Done(first.Company, new JournalSubject(JournalSubjectKind.Event, input.Event));
    }
}
