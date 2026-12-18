using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Knowledge;
using Suwstocks.Ontology.Thesis;

namespace Suwstocks.Ontology.Threads;

public sealed class AssignVerdict : ActionDefinition<AssignVerdictInput>
{
    private static readonly VerdictKind[] TowardAssumption = [VerdictKind.Supports, VerdictKind.Pressures, VerdictKind.Breaks];

    public override ActionName Name => ActionName.AssignVerdict;

    public override string Description =>
        "Judges one event of a company that has a thesis, with the reason why: toward one assumption (verdict supports, pressures or breaks, "
        + "with the assumption's id), important but outside the thesis (outside-thesis, no assumption: its thread carries the thesis proposal "
        + "the story calls for, see open-thread and extend-thread), or noise for the thesis (noise, no assumption: "
        + "it stays reachable but never reaches the reading list). An event has one current verdict per assumption and one outside the "
        + "assumptions; a new verdict replaces it and the old one stays in the history. A verdict never changes an assumption's state: when "
        + "the event moves where the assumption stands, its thread proposes the new state to the owner (open-thread, extend-thread). "
        + "Then open or extend a thread with the event.";

    public override IReadOnlySet<Actor> Actors => AllowedActors.OwnerAndAgents;

    internal override async Task<ActionOutcome<ActionEffect>> RunAsync(
        AssignVerdictInput input,
        ActionScope scope,
        CancellationToken cancellationToken
    )
    {
        if (input.Verdict is not { } verdict)
        {
            return Refuse(ActionRefusal.VerdictInvalid);
        }
        if (await EventStore.FindForChangeAsync(scope, input.Event, cancellationToken) is not { } @event)
        {
            return Refuse(ActionRefusal.EventUnknown);
        }
        if (await ThesisStore.ThesisForChangeAsync(scope, @event.Company, cancellationToken) is not AcceptedThesis)
        {
            return Refuse(ActionRefusal.ThesisMissing);
        }
        if (TowardAssumption.Contains(verdict) != input.Assumption.HasValue)
        {
            return Refuse(ActionRefusal.VerdictInvalid);
        }
        if (AssumptionRules.Trimmed(input.Reason) is null)
        {
            return Refuse(ActionRefusal.ReasonMissing);
        }
        if (
            input.Assumption is { } id
            && (
                await ThesisStore.AssumptionForChangeAsync(scope, id, cancellationToken) is not { } assumption
                || assumption.Company != @event.Company
            )
        )
        {
            return Refuse(ActionRefusal.AssumptionUnknown);
        }
        var previous = await ThreadStore.CurrentVerdictAsync(scope, @event.Id, input.Assumption, cancellationToken);
        if (previous?.Kind == verdict)
        {
            return Refuse(ActionRefusal.VerdictUnchanged);
        }
        var verdictId = await ThreadStore.ReplaceVerdictAsync(scope, @event.Id, input.Assumption, verdict, cancellationToken);
        return Done(@event.Company, new JournalSubject(JournalSubjectKind.Verdict, verdictId));
    }
}
