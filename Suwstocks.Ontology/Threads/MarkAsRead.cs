using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Threads;

public sealed class MarkAsRead : ActionDefinition<ReadingEntryInput>
{
    public override ActionName Name => ActionName.MarkAsRead;

    public override string Description =>
        "Marks an entry of the owner's reading list as read (a thread, a thesis proposal or a finished research run, by its kind and id): "
        + "it leaves the list until its thread gets a new event; a thread's waiting thesis proposal is read with it. The screen does this when the owner opens an entry or moves past it.";

    public override IReadOnlySet<Actor> Actors => AllowedActors.Owner;

    internal override Task<ActionOutcome<ActionEffect>> RunAsync(
        ReadingEntryInput input,
        ActionScope scope,
        CancellationToken cancellationToken
    ) => ReadingMarks.SetAsync(input, scope, read: true, cancellationToken);
}
