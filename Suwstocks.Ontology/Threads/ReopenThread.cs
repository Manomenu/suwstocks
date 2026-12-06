using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Threads;

public sealed class ReopenThread : ActionDefinition<ThreadInput>
{
    public override ActionName Name => ActionName.ReopenThread;

    public override string Description =>
        "Reopens a closed thread on the owner's word, for example a story closed as noise by mistake: it comes back to the company page and, "
        + "while it holds what the owner has not read, to the reading list.";

    public override IReadOnlySet<Actor> Actors => AllowedActors.Owner;

    internal override async Task<ActionOutcome<ActionEffect>> RunAsync(
        ThreadInput input,
        ActionScope scope,
        CancellationToken cancellationToken
    )
    {
        if (await ThreadStore.ThreadForChangeAsync(scope, input.Thread, cancellationToken) is not { } thread)
        {
            return Refuse(ActionRefusal.ThreadUnknown);
        }
        if (thread.ClosedAs is null)
        {
            return Refuse(ActionRefusal.ThreadNotClosed);
        }
        await ThreadStore.CloseAsync(scope, thread.Id, closure: null, cancellationToken);
        return Done(thread.Company, new JournalSubject(JournalSubjectKind.Thread, thread.Id));
    }
}
