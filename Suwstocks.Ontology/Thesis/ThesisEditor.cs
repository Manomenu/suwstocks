using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Companies;
using Suwstocks.Ontology.Knowledge;

namespace Suwstocks.Ontology.Thesis;

internal static class ThesisEditor
{
    internal const int MaxThesisLength = 500;

    public static ThesisChangeInput InputOf(string company, ThesisEdit edit) =>
        new(
            company,
            edit.Sentence,
            edit.MarketBlind,
            [.. edit.Assumptions.Select(one => new AssumptionChange(one.Change, one.Assumption, one.Draft, one.Facts, one.Events))]
        );

    public static async Task<ActionOutcome<PlannedEdit>> PlanAsync(
        ActionScope scope,
        ThesisChangeInput input,
        bool proposed,
        CancellationToken cancellationToken
    )
    {
        if (Ticker.Parse(input.Company) is not { } company)
        {
            return Refused(ActionRefusal.TickerInvalid);
        }
        if (await CompanyStore.FindForChangeAsync(scope, company, cancellationToken) is null)
        {
            return Refused(ActionRefusal.CompanyUnknown);
        }
        var before = await ThesisStore.ThesisForChangeAsync(scope, company.Value, cancellationToken);
        var current = await ThesisStore.AssumptionsForChangeAsync(scope, company.Value, cancellationToken);
        if (input.Sentence is not null && AssumptionRules.Trimmed(input.Sentence) is null)
        {
            return Refused(ActionRefusal.ThesisIncomplete);
        }
        var planned = new List<PlannedAssumption>();
        foreach (var change in input.Assumptions ?? [])
        {
            if (
                (await PlanAsync(scope, company, change, current, planned, proposed, cancellationToken)).IsRefused(
                    out var one,
                    out var refused
                )
            )
            {
                return Refused(refused);
            }
            planned.Add(one);
        }
        var sentence = AssumptionRules.Trimmed(input.Sentence);
        if (sentence?.Length > MaxThesisLength)
        {
            return Refused(ActionRefusal.ThesisTooLong);
        }
        var marketBlind = input.MarketBlind?.Trim();
        if (sentence is null && marketBlind is null && planned.Count == 0)
        {
            return Refused(ActionRefusal.ChangeEmpty);
        }
        var remaining =
            current.Count
            + planned.Count(one => one.Change == AssumptionChangeKind.Add)
            - planned.Count(one => one.Change == AssumptionChangeKind.Remove);
        if ((sentence ?? before?.Sentence) is null || remaining < 1)
        {
            return Refused(ActionRefusal.ThesisIncomplete);
        }
        return ActionOutcome<PlannedEdit>.Of(new PlannedEdit(before, sentence, marketBlind, planned, current));
    }

    public static async Task<ThesisEdit> ApplyAsync(
        ActionScope scope,
        string company,
        PlannedEdit plan,
        CancellationToken cancellationToken
    )
    {
        var marketBlind = plan.MarketBlind is null ? plan.Before?.MarketBlind : AssumptionRules.Trimmed(plan.MarketBlind);
        var sentence = plan.Sentence ?? plan.Before?.Sentence;
        await ThesisStore.SaveThesisAsync(scope, company, new ThesisRow(sentence, marketBlind, NoThesis: null), cancellationToken);
        if (plan.Before?.Sentence is null && Ticker.Parse(company) is { } ticker)
        {
            await CompanyStore.SetFollowedAsync(scope, ticker, followed: true, cancellationToken);
            await scope.RunAlongAsync(
                new ResearchCompany(),
                new ResearchCompanyInput(ticker.Value),
                Actor.OwnerViaAgent,
                cancellationToken
            );
        }
        var next = plan.Current.Select(one => one.Position).DefaultIfEmpty(0).Max() + 1;
        var applied = new List<AssumptionEdit>();
        foreach (var (shown, one) in plan.Shown.Assumptions.Zip(plan.Assumptions))
        {
            switch (one)
            {
                case { Change: AssumptionChangeKind.Add, Draft: { } draft }:
                    applied.Add(
                        shown with
                        {
                            Assumption = await ThesisStore.AddAssumptionAsync(scope, company, next++, draft, cancellationToken),
                        }
                    );
                    break;
                case { Change: AssumptionChangeKind.Reword, Target: { } target, Draft: { } draft }:
                    await ThesisStore.RewordAsync(scope, target.Id, draft, cancellationToken);
                    applied.Add(shown);
                    break;
                case { Change: AssumptionChangeKind.Replace, Target: { } target, Draft: { } draft }:
                    await ThesisStore.RemoveAssumptionAsync(scope, target.Id, cancellationToken);
                    var replacement = await ThesisStore.AddAssumptionAsync(scope, company, target.Position, draft, cancellationToken);
                    applied.Add(shown with { Assumption = replacement, Replaced = target.Id });
                    break;
                case { Change: AssumptionChangeKind.Remove, Target: { } target }:
                    await ThesisStore.RemoveAssumptionAsync(scope, target.Id, cancellationToken);
                    applied.Add(shown);
                    break;
                default:
                    throw new InvalidOperationException($"A planned {one.Change} lacks what PlanAsync checked.");
            }
        }
        return plan.Shown with { Assumptions = applied };
    }

    private static async Task<ActionOutcome<PlannedAssumption>> PlanAsync(
        ActionScope scope,
        Ticker company,
        AssumptionChange change,
        IReadOnlyList<AssumptionRow> current,
        IReadOnlyList<PlannedAssumption> planned,
        bool proposed,
        CancellationToken cancellationToken
    )
    {
        if (change.Change is not { } kind)
        {
            return ActionOutcome<PlannedAssumption>.Of(ActionRefusal.AssumptionIncomplete);
        }
        AssumptionRow? target = null;
        if (kind != AssumptionChangeKind.Add)
        {
            target = current.FirstOrDefault(one => one.Id == change.Assumption);
            if (target is null || planned.Any(one => one.Target?.Id == target.Id))
            {
                return ActionOutcome<PlannedAssumption>.Of(ActionRefusal.AssumptionUnknown);
            }
        }
        var facts = change.Facts ?? [];
        var events = change.Events ?? [];
        if (kind == AssumptionChangeKind.Remove)
        {
            return ActionOutcome<PlannedAssumption>.Of(new PlannedAssumption(kind, target, null, facts, events));
        }
        if (AssumptionRules.Check(change.Draft, company).IsRefused(out var draft, out var refused))
        {
            return ActionOutcome<PlannedAssumption>.Of(refused);
        }
        if (proposed && facts.Count + events.Count == 0)
        {
            return ActionOutcome<PlannedAssumption>.Of(ActionRefusal.BasisMissing);
        }
        if (
            !await KnowledgeStore.AllObservationsOfAsync(scope, company.Value, facts, cancellationToken)
            || !await EventStore.AllEventsOfAsync(scope, company.Value, events, cancellationToken)
        )
        {
            return ActionOutcome<PlannedAssumption>.Of(ActionRefusal.BasisUnknown);
        }
        return ActionOutcome<PlannedAssumption>.Of(new PlannedAssumption(kind, target, draft, facts, events));
    }

    private static ActionOutcome<PlannedEdit> Refused(ActionRefusal reason) => ActionOutcome<PlannedEdit>.Of(reason);
}
