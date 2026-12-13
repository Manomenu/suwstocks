using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Companies;

namespace Suwstocks.Ontology.Knowledge;

internal static class KnowledgeShape
{
    public static CompanyKnowledge Of(KnowledgeRows rows, IReadOnlyList<Company> competitorOf, DateOnly today)
    {
        var sources = rows.Sources.ToLookup(row => row.Backs, row => row.ToSource());
        var observations = rows.Observations.ToLookup(row => row.Slot);
        var known = rows
            .Slots.Select(row => (Row: row, Slot: SlotOf(row, observations[row.Id], sources)))
            .Where(known => known.Slot.Observations.Count > 0)
            .ToList();
        IEnumerable<(SlotRow Row, Slot Slot)> In(FundamentalPart part)
        {
            return known.Where(one => IndicatorRule.Of(one.Slot.Indicator).Part == part);
        }

        return new CompanyKnowledge(
            RevenueEngines: [.. Named(In(FundamentalPart.RevenueEngine), FundamentalPart.RevenueEngine)],
            CostLines: [.. Named(In(FundamentalPart.CostLine), FundamentalPart.CostLine)],
            Result: PerPeriod([.. In(FundamentalPart.Result).Select(one => one.Slot)], FundamentalPart.Result),
            Competitors:
            [
                .. In(FundamentalPart.Competitor)
                    .GroupBy(one => one.Row.Competitor)
                    .Select(group =>
                    {
                        var row = group.First().Row;
                        return new Fundamental(
                            Name: null,
                            new Company(row.Competitor ?? "", row.CompetitorName ?? "", row.CompetitorFollowed ?? false),
                            Complete(group.Select(one => one.Slot), FundamentalPart.Competitor, period: null)
                        );
                    }),
            ],
            Initiatives: [.. Named(In(FundamentalPart.Initiative), FundamentalPart.Initiative)],
            Capital: PerPeriod([.. In(FundamentalPart.Capital).Select(one => one.Slot)], FundamentalPart.Capital),
            Management: Complete(In(FundamentalPart.Management).Select(one => one.Slot), FundamentalPart.Management, period: null),
            CompetitorOf: competitorOf,
            Factors: [.. Named(In(FundamentalPart.Factor), FundamentalPart.Factor)],
            Promises: Promises(rows, [.. known.Select(one => (one.Row.Subject, one.Slot))], today)
        );
    }

    private static IReadOnlyList<Promise> Promises(KnowledgeRows rows, IReadOnlyList<(string? Subject, Slot Slot)> slots, DateOnly today)
    {
        var sources = rows.PromiseSources.ToLookup(row => row.Backs, row => row.ToSource());
        return
        [
            .. rows
                .Promises.Where(row => sources[row.Id].Any())
                .Select(row =>
                {
                    var target = row.Target;
                    var backing = sources[row.Id].ToList();
                    return new Promise(
                        row.Id,
                        new PromiseAuthor(KebabCase.Parse<PromiseAuthorKind>(row.AuthorKind), row.Author),
                        row.Words,
                        backing.Min(source => source.PublishedOn),
                        row.Deadline,
                        target,
                        PromiseSettlement.Of(target, row.Deadline, slots, today),
                        backing
                    );
                }),
        ];
    }

    private static Slot SlotOf(SlotRow row, IEnumerable<ObservationRow> rows, ILookup<long, Source> sources)
    {
        var claims = rows.OrderBy(observation => observation.Id)
            .Select(observation => (Row: observation, Sources: sources[observation.Id].ToList()))
            .ToList();
        var backing = claims.Select(claim => (claim.Row.Id, Primary: claim.Sources.Any(source => source.Primary))).ToList();
        var indicator = KebabCase.Parse<Indicator>(row.Indicator);
        var rule = IndicatorRule.Of(indicator);
        return new Slot(
            row.Id,
            indicator,
            rule.Kind,
            row.Period,
            [
                .. claims.Select(
                    (claim, index) =>
                        new Observation(
                            claim.Row.Id,
                            claim.Row.Value,
                            rule.Accumulates ? ObservationStatus.Current : CurrentObservation.StatusOf(backing[index], backing),
                            new DateTimeOffset(claim.Row.RecordedAt),
                            claim.Sources
                        )
                ),
            ]
        );
    }

    private static IEnumerable<Fundamental> Named(IEnumerable<(SlotRow Row, Slot Slot)> slots, FundamentalPart part) =>
        slots
            .GroupBy(one => one.Row.Subject?.ToUpperInvariant())
            .Select(group => new Fundamental(
                group.First().Row.Subject,
                Competitor: null,
                Complete(group.Select(one => one.Slot), part, period: null)
            ));

    private static IReadOnlyList<Slot> PerPeriod(IReadOnlyList<Slot> slots, FundamentalPart part)
    {
        var periods = slots.Select(slot => slot.Period).Distinct().OrderDescending(StringComparer.Ordinal).ToList();
        return periods.Count == 0
            ? Complete([], part, period: null)
            : [.. periods.SelectMany(period => Complete(slots.Where(slot => slot.Period == period), part, period))];
    }

    private static IReadOnlyList<Slot> Complete(IEnumerable<Slot> slots, FundamentalPart part, string? period)
    {
        var known = slots.ToList();
        return
        [
            .. IndicatorRule
                .InPart(part)
                .SelectMany(indicator =>
                {
                    var of = known
                        .Where(slot => slot.Indicator == indicator)
                        .OrderByDescending(slot => slot.Period, StringComparer.Ordinal)
                        .ToList();
                    return of.Count > 0 ? of : [new Slot(Id: null, indicator, IndicatorRule.Of(indicator).Kind, period, [])];
                }),
        ];
    }
}
