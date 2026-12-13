using System.Diagnostics;
using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Companies;
using Suwstocks.Ontology.Knowledge;

namespace Suwstocks.Ontology.Thesis;

internal static class AssumptionRules
{
    public static ActionOutcome<CheckedDraft> Check(AssumptionDraft? draft, Ticker company)
    {
        if (
            draft is not { Kind: { } kind, Watch: { } watch }
            || Trimmed(draft.Claim) is not { } claim
            || Trimmed(draft.Threshold) is not { } threshold
            || Trimmed(draft.Horizon) is not { } horizon
        )
        {
            return ActionOutcome<CheckedDraft>.Of(ActionRefusal.AssumptionIncomplete);
        }
        return Watch(watch, company) is { } looksAt
            ? ActionOutcome<CheckedDraft>.Of(new CheckedDraft(kind, claim, looksAt, threshold, horizon))
            : ActionOutcome<CheckedDraft>.Of(ActionRefusal.WatchInvalid);
    }

    public static string? Trimmed(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    private static CheckedWatch? Watch(AssumptionWatch watch, Ticker company)
    {
        if (watch is { Indicator: null, Event: { } kind, Subject: null } && Trimmed(watch.Period) is null)
        {
            return new CheckedWatch(null, null, null, null, kind);
        }
        if (watch is not { Indicator: { } indicator, Event: null })
        {
            return null;
        }
        var rule = IndicatorRule.Of(indicator);
        if (!rule.SubjectFits(watch.Subject, company))
        {
            return null;
        }
        string? period = null;
        if (Trimmed(watch.Period) is { } given && !rule.TryPeriod(given, out period))
        {
            return null;
        }
        return rule.Part switch
        {
            FundamentalPart.Competitor => new CheckedWatch(indicator, null, Ticker.Parse(watch.Subject?.Ticker)?.Value, period, null),
            FundamentalPart.RevenueEngine or FundamentalPart.CostLine or FundamentalPart.Initiative => new CheckedWatch(
                indicator,
                Trimmed(watch.Subject?.Name),
                null,
                period,
                null
            ),
            FundamentalPart.Factor => null,
            FundamentalPart.Result or FundamentalPart.Capital or FundamentalPart.Management => new CheckedWatch(
                indicator,
                null,
                null,
                period,
                null
            ),
            _ => throw new UnreachableException($"The part {rule.Part} has no watch."),
        };
    }
}
