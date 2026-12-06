using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Thesis;

namespace Suwstocks.Ontology.Threads;

public sealed class CloseThread : ActionDefinition<CloseThreadInput>
{
    public override ActionName Name => ActionName.CloseThread;

    public override string Description =>
        "Closes an open thread, as resolved (the story ended) or as noise (it does not matter for the thesis; only on the owner's word). "
        + "A closed thread leaves the reading list and the company page but stays readable; a later event of the story does not reopen it.";

    public override IReadOnlySet<Actor> Actors => AllowedActors.Everyone;

    internal override async Task<ActionOutcome<ActionEffect>> RunAsync(
        CloseThreadInput input,
        ActionScope scope,
        CancellationToken cancellationToken
    )
    {
        if (await ThreadStore.ThreadForChangeAsync(scope, input.Thread, cancellationToken) is not { } thread)
        {
            return Refuse(ActionRefusal.ThreadUnknown);
        }
        if (input.As is not { } closure)
        {
            return Refuse(ActionRefusal.ThreadIncomplete);
        }
        if (closure == ThreadClosure.Noise && !AllowedActors.Owner.Contains(scope.Actor))
        {
            return Refuse(ActionRefusal.ActorNotAllowed);
        }
        if (thread.ClosedAs is not null)
        {
            return Refuse(ActionRefusal.ThreadClosed);
        }
        await ThreadStore.CloseAsync(scope, thread.Id, closure, cancellationToken);
        return Done(thread.Company, new JournalSubject(JournalSubjectKind.Thread, thread.Id));
    }
}
