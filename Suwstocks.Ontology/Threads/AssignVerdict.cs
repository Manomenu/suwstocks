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
        + "with the assumption's id), important but outside the thesis (outside-thesis, no assumption, with the proposal: the draft of the "
        + "assumption the event calls for, which becomes a thesis proposal waiting for the owner), or noise for the thesis (noise, no assumption: "
        + "it stays reachable but never reaches the reading list). An event has one current verdict per assumption and one outside the "
        + "assumptions; a new verdict replaces it and the old one stays in the history. Pressures sets the assumption under pressure and "
        + "breaks sets it broken, with this event as the cause. Then open or extend a thread with the event (open-thread, extend-thread).";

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
        if (await ThesisStore.ThesisForChangeAsync(scope, @event.Company, cancellationToken) is not { Sentence: not null })
        {
            return Refuse(ActionRefusal.ThesisMissing);
        }
        var proposes = verdict == VerdictKind.OutsideThesis;
        if (TowardAssumption.Contains(verdict) != input.Assumption.HasValue || proposes != (input.Proposal is not null))
        {
            return Refuse(ActionRefusal.VerdictInvalid);
        }
        if (AssumptionRules.Trimmed(input.Reason) is not { } reason)
        {
            return Refuse(ActionRefusal.ReasonMissing);
        }
        AssumptionRow? assumption = null;
        if (input.Assumption is { } id)
        {
            assumption = await ThesisStore.AssumptionForChangeAsync(scope, id, cancellationToken);
            if (assumption is null || assumption.Company != @event.Company)
            {
                return Refuse(ActionRefusal.AssumptionUnknown);
            }
        }
        var previous = await ThreadStore.CurrentVerdictAsync(scope, @event.Id, input.Assumption, cancellationToken);
        if (previous?.Kind == verdict)
        {
            return Refuse(ActionRefusal.VerdictUnchanged);
        }
        VerdictStateChange? stateChange = null;
        if (assumption is not null)
        {
            var current = assumption.CurrentState;
            if (previous?.StateToRestore(assumption) is { } restored)
            {
                var undone = await ChangeStateAsync(scope, assumption.Id, restored, @event.Id, reason, cancellationToken);
                if (undone.IsRefused(out _, out var refused))
                {
                    return Refuse(refused);
                }
                current = restored;
            }
            if (StateAfter(verdict, current) is { } state)
            {
                var changed = await ChangeStateAsync(scope, assumption.Id, state, @event.Id, reason, cancellationToken);
                if (changed.IsRefused(out var effect, out var refused))
                {
                    return Refuse(refused);
                }
                stateChange = effect.Subject is { } change ? new VerdictStateChange(change.Id, current) : null;
            }
        }
        var verdictId = await ThreadStore.ReplaceVerdictAsync(scope, @event.Id, input.Assumption, verdict, stateChange, cancellationToken);
        if (proposes)
        {
            var proposed = await scope.RunAlongAsync(
                new ProposeThesisChange(),
                new ThesisChangeInput(
                    @event.Company,
                    Assumptions: [new AssumptionChange(AssumptionChangeKind.Add, Draft: input.Proposal, Events: [@event.Id])],
                    Reason: reason
                ),
                cancellationToken
            );
            if (proposed.IsRefused(out _, out var refused))
            {
                return Refuse(refused);
            }
        }
        return Done(@event.Company, new JournalSubject(JournalSubjectKind.Verdict, verdictId));
    }

    private static Task<ActionOutcome<ActionEffect>> ChangeStateAsync(
        ActionScope scope,
        long assumption,
        AssumptionState state,
        long @event,
        string reason,
        CancellationToken cancellationToken
    ) =>
        scope.RunAlongAsync(
            new ChangeAssumptionState(),
            new ChangeAssumptionStateInput(assumption, state, @event, reason),
            cancellationToken
        );

    private static AssumptionState? StateAfter(VerdictKind verdict, AssumptionState current)
    {
        if (verdict == VerdictKind.Breaks && current != AssumptionState.Broken)
        {
            return AssumptionState.Broken;
        }
        return verdict == VerdictKind.Pressures && current is AssumptionState.Holds or AssumptionState.Strengthened
            ? AssumptionState.UnderPressure
            : null;
    }
}
