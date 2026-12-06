using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Companies;

public sealed class FinishResearch : ActionDefinition<FinishResearchInput>
{
    public override ActionName Name => ActionName.FinishResearch;

    public override string Description =>
        "Ends a running research run, named by its id, with how many facts, events and documents it recorded, how many news items it read, the answers to its questions, how many days back it looked when it was the first research after the first thesis (none otherwise), or with the reason it failed; the reason of the entry is the run's summary. Only the product's researcher runs it; Claude cannot.";

    public override IReadOnlySet<Actor> Actors => AllowedActors.Researcher;

    internal override async Task<ActionOutcome<ActionEffect>> RunAsync(
        FinishResearchInput input,
        ActionScope scope,
        CancellationToken cancellationToken
    )
    {
        return await ResearchStore.EndAsync(scope, input, cancellationToken) is { } company
            ? Done(company, new JournalSubject(JournalSubjectKind.ResearchRun, input.Run))
            : Refuse(ActionRefusal.ResearchNotRunning);
    }
}
