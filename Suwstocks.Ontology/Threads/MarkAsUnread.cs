using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Threads;

public sealed class MarkAsUnread : ActionDefinition<ReadingEntryInput>
{
    public override ActionName Name => ActionName.MarkAsUnread;

    public override string Description =>
        "Puts an entry the owner marked as read back on his reading list (a thread, a thesis proposal or a finished research run, by its kind and id): what \"Cofnij\" does on the screen.";

    public override IReadOnlySet<Actor> Actors => AllowedActors.Owner;

    internal override Task<ActionOutcome<ActionEffect>> RunAsync(
        ReadingEntryInput input,
        ActionScope scope,
        CancellationToken cancellationToken
    ) => ReadingMarks.SetAsync(input, scope, read: false, cancellationToken);
}
