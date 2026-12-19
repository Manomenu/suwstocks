using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Thesis;

public sealed class ProposeThesisChange : ActionDefinition<ThesisChangeInput>
{
    public override ActionName Name => ActionName.ProposeThesisChange;

    public override string Description =>
        "Proposes a company's first thesis or a change to it, which waits for the owner to accept or reject it; nothing in the thesis changes until then. "
        + "A thesis is a short text of a few sentences, at most 500 characters (the sentence field; leave it out to keep the current one), an optional line on what the market does not see "
        + "(marketBlind; an empty string removes it) and at least one assumption. Each item of assumptions is a change: add (a draft), reword "
        + "(the assumption's id and its new draft: it keeps its identity and history), replace (the id and the draft of the one that replaces "
        + "it: a new history starts) or remove (only the id). A draft has a kind, a claim, what it looks at in the company's knowledge "
        + "(watch: an indicator with its subject and optionally a period, or an event kind), a breaking threshold and a time horizon. "
        + "An assumption that looks at an indicator taking a number may also have a numeric threshold (numericThreshold: breaks below or above a number in the indicator's unit) beside the one in words: "
        + "the app then checks every new fact of it itself and proposes the state broken when the latest period's fact crosses it, so only a threshold that can be counted gets one. "
        + "Every proposed assumption names the facts it follows from: facts (observation ids) or events (event ids) of the company's knowledge, "
        + "never an analyst's opinion or another company's price.";

    public override IReadOnlySet<Actor> Actors => AllowedActors.AgentsOrOnOwnersBehalf;

    internal override async Task<ActionOutcome<ActionEffect>> RunAsync(
        ThesisChangeInput input,
        ActionScope scope,
        CancellationToken cancellationToken
    )
    {
        if ((await ThesisEditor.PlanAsync(scope, input, proposed: true, cancellationToken)).IsRefused(out var planned, out var reason))
        {
            return Refuse(reason);
        }
        var company = input.Company.Trim().ToUpperInvariant();
        var id = await ThesisStore.AddChangeAsync(scope, company, planned.Shown, ProposalStatus.Waiting, cancellationToken);
        return Done(company, new JournalSubject(JournalSubjectKind.ThesisChange, id));
    }
}
