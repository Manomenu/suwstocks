using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Thesis;

public sealed class ChangeThesis : ActionDefinition<ThesisChangeInput>
{
    public override ActionName Name => ActionName.ChangeThesis;

    public override string Description =>
        "Changes a company's thesis directly, on the owner's word: the thesis text (the sentence field: a few sentences, at most 500 characters), the line on what the market does not see (an empty string removes it) "
        + "and its assumptions, each item an add, reword (keeps the assumption's identity and history), replace (starts a new history) or remove, "
        + "in the same shape as propose-thesis-change. The owner's own first thesis makes the company followed and starts its research, which looks back over the last days the settings name.";

    public override IReadOnlySet<Actor> Actors => AllowedActors.Owner;

    internal override async Task<ActionOutcome<ActionEffect>> RunAsync(
        ThesisChangeInput input,
        ActionScope scope,
        CancellationToken cancellationToken
    )
    {
        if ((await ThesisEditor.PlanAsync(scope, input, proposed: false, cancellationToken)).IsRefused(out var planned, out var reason))
        {
            return Refuse(reason);
        }
        var company = input.Company.Trim().ToUpperInvariant();
        var applied = await ThesisEditor.ApplyAsync(scope, company, planned, cancellationToken);
        var id = await ThesisStore.AddChangeAsync(scope, company, applied, ProposalStatus.Accepted, cancellationToken);
        return Done(company, new JournalSubject(JournalSubjectKind.ThesisChange, id));
    }
}
