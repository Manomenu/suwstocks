using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Knowledge;

public sealed class SplitEvent : ActionDefinition<SplitEventInput>
{
    public override ActionName Name => ActionName.SplitEvent;

    public override string Description =>
        "Splits an event that was two happenings: the named sources of the event move to a new event with its own kind, title and day; at least one source stays.";

    public override IReadOnlySet<Actor> Actors => AllowedActors.OwnerAndAgents;

    internal override async Task<ActionOutcome<ActionEffect>> RunAsync(
        SplitEventInput input,
        ActionScope scope,
        CancellationToken cancellationToken
    )
    {
        if (await EventStore.FindForChangeAsync(scope, input.Event, cancellationToken) is not { } split)
        {
            return Refuse(ActionRefusal.EventUnknown);
        }
        if (input.Kind is not { } kind || string.IsNullOrWhiteSpace(input.Title) || input.OccurredOn == default)
        {
            return Refuse(ActionRefusal.EventIncomplete);
        }
        if (kind.CollectedByCode())
        {
            return Refuse(ActionRefusal.KindCollectedByCode);
        }
        var held = await EventStore.SourcesOfAsync(scope, split.Id, cancellationToken);
        var moving = (input.Sources ?? []).Distinct().ToList();
        if (moving.Count == 0 || moving.Count >= held.Count || moving.Except(held).Any())
        {
            return Refuse(ActionRefusal.SplitInvalid);
        }
        var added = await EventStore.AddAsync(scope, split.Company, kind, input.Title.Trim(), input.OccurredOn, null, cancellationToken);
        await EventStore.MoveSourcesAsync(scope, split.Id, added, moving, cancellationToken);
        return Done(split.Company, new JournalSubject(JournalSubjectKind.Event, added));
    }
}
