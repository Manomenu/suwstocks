using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Knowledge;

namespace Suwstocks.Ontology.Thesis;

public sealed record AssumptionRow(
    long Id,
    string Company,
    int Position,
    string Kind,
    string Claim,
    string? Indicator,
    string? Subject,
    string? Competitor,
    string? Period,
    string? EventKind,
    string Threshold,
    string Horizon,
    string? ThresholdBreaks,
    decimal? ThresholdNumber,
    string? State,
    DateTime? StateAt,
    long? StateId
)
{
    internal const string Columns = """
        a.id, a.company, a.position, a.kind, a.claim, a.indicator, a.subject, a.competitor, a.period, a.event_kind AS EventKind,
        a.threshold, a.horizon, a.threshold_breaks AS ThresholdBreaks, a.threshold_number AS ThresholdNumber, latest.state, latest.at AS StateAt, latest.id AS StateId
        FROM assumptions a
        LEFT JOIN LATERAL (SELECT s.id, s.state, s.at FROM assumption_states s WHERE s.assumption = a.id ORDER BY s.id DESC LIMIT 1) latest ON true
        """;

    internal AssumptionState CurrentState => State is null ? AssumptionState.Holds : KebabCase.Parse<AssumptionState>(State);

    internal Assumption ToAssumption() =>
        new(
            Id,
            KebabCase.Parse<AssumptionKind>(Kind),
            Claim,
            new CheckedWatch(
                Indicator is null ? null : KebabCase.Parse<Indicator>(Indicator),
                Subject,
                Competitor,
                Period,
                EventKind is null ? null : KebabCase.Parse<EventKind>(EventKind)
            ).Shown,
            Threshold,
            Horizon,
            CurrentState,
            NumericThreshold
        );

    internal NumericThreshold? NumericThreshold =>
        ThresholdBreaks is { } side && ThresholdNumber is { } number
            ? new NumericThreshold(KebabCase.Parse<ThresholdSide>(side), number)
            : null;
}
