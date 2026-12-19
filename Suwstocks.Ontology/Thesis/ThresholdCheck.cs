using Dapper;
using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Knowledge;

namespace Suwstocks.Ontology.Thesis;

internal static class ThresholdCheck
{
    public static async Task RunAsync(ActionScope scope, string company, CancellationToken cancellationToken)
    {
        foreach (var assumption in await ThesisStore.AssumptionsForChangeAsync(scope, company, cancellationToken))
        {
            if (
                assumption is not { NumericThreshold: { } threshold, Indicator: not null }
                || assumption.CurrentState == AssumptionState.Broken
                || await CrossingAsync(scope, assumption, threshold, cancellationToken) is not { } crossing
                || await ThesisStore.DecidedOnAsync(scope, assumption.Id, crossing.Observation, cancellationToken)
            )
            {
                continue;
            }
            if (await ProposeAsync(scope, assumption, crossing, cancellationToken) is { } proposal)
            {
                scope.Ran(
                    new RanAlong(
                        Actor.ThresholdCheck,
                        ActionName.ProposeThesisChange,
                        new ActionEffect(company, new JournalSubject(JournalSubjectKind.ThesisChange, proposal)),
                        null
                    )
                );
            }
        }
    }

    private static async Task<long?> ProposeAsync(
        ActionScope scope,
        AssumptionRow assumption,
        ThresholdCrossing crossing,
        CancellationToken cancellationToken
    )
    {
        var broken = new StateEdit(assumption.Id, assumption.Claim, AssumptionState.Broken, [], crossing);
        if (await ThesisStore.WaitingStateAsync(scope, assumption.Id, cancellationToken) is not var (id, waiting))
        {
            return await ThesisStore.AddChangeAsync(
                scope,
                assumption.Company,
                new ThesisEdit(Sentence: null, MarketBlind: null, Assumptions: [], broken),
                ProposalStatus.Waiting,
                cancellationToken
            );
        }
        if (waiting.State is { State: AssumptionState.Broken, Crossing.Observation: var known } && known == crossing.Observation)
        {
            return null;
        }
        var events = waiting.State?.Events ?? [];
        await ThesisStore.ReviseAsync(scope, id, waiting with { State = broken with { Events = events } }, cancellationToken);
        return id;
    }

    private static async Task<ThresholdCrossing?> CrossingAsync(
        ActionScope scope,
        AssumptionRow assumption,
        NumericThreshold threshold,
        CancellationToken cancellationToken
    )
    {
        var slots = await scope.Connection.QueryAsync<ThresholdSlotRow>(
            scope.Command(
                """
                SELECT s.id, s.period FROM slots s
                WHERE s.company = @company AND s.indicator = @indicator AND lower(s.subject) IS NOT DISTINCT FROM lower(@subject)
                    AND s.competitor IS NOT DISTINCT FROM @competitor AND (@period::text IS NULL OR s.period = @period)
                    AND EXISTS (SELECT 1 FROM observations o WHERE o.slot = s.id)
                """,
                new
                {
                    company = assumption.Company,
                    indicator = assumption.Indicator,
                    subject = assumption.Subject,
                    competitor = assumption.Competitor,
                    period = assumption.Period,
                },
                cancellationToken
            )
        );
        if (slots.OrderByDescending(slot => PeriodOrder(slot.Period)).FirstOrDefault() is not { } latest)
        {
            return null;
        }
        var claims = await KnowledgeStore.ClaimsAsync(scope, latest.Id, cancellationToken);
        var current = CurrentObservation.Of(claims.Select(claim => (claim.Row.Id, claim.Primary)));
        if (
            claims.FirstOrDefault(claim => claim.Row.Id == current) is not { Primary: true, Row: { Number: { } value } row }
            || !threshold.CrossedBy(value)
        )
        {
            return null;
        }
        var source = await scope.Connection.QueryFirstAsync<ThresholdSourceRow>(
            scope.Command(
                """
                SELECT src.kind, src.title, src.published_on AS PublishedOn
                FROM observation_sources os JOIN sources src ON src.id = os.source
                WHERE os.observation = @observation AND src.kind <> ALL(@secondary)
                ORDER BY src.published_on, src.id
                """,
                new { observation = row.Id, secondary = Source.Secondary.Select(KebabCase.Of).ToArray() },
                cancellationToken
            )
        );
        var indicator = KebabCase.Parse<Indicator>(assumption.Indicator ?? "");
        return new ThresholdCrossing(
            row.Id,
            indicator,
            latest.Period,
            value,
            IndicatorRule.Of(indicator).Kind,
            threshold,
            KebabCase.Parse<SourceKind>(source.Kind),
            source.Title,
            source.PublishedOn,
            new DateTimeOffset(DateTime.SpecifyKind(row.RecordedAt, DateTimeKind.Utc))
        );
    }

    private static (int Year, int Quarter, int Annual) PeriodOrder(string? period) =>
        period is null ? (0, 0, 0)
        : period.Length > 4 ? (int.Parse(period[..4], System.Globalization.CultureInfo.InvariantCulture), period[^1] - '0', 0)
        : (int.Parse(period, System.Globalization.CultureInfo.InvariantCulture), 4, 1);
}
