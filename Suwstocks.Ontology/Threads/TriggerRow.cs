using System.Diagnostics;
using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Thesis;

namespace Suwstocks.Ontology.Threads;

public sealed record TriggerRow(
    long Assumption,
    long Event,
    string Title,
    DateOnly OccurredOn,
    string Verdict,
    string? Status,
    string? State
)
{
    internal const string Select = """
        SELECT v.assumption, e.id AS Event, e.title, e.occurred_on AS OccurredOn, v.verdict, tc.status, tc.edit -> 'state' ->> 'state' AS State
        FROM verdicts v
        JOIN events e ON e.id = v.event
        LEFT JOIN LATERAL (
            SELECT c.status, c.edit FROM thesis_changes c
            WHERE (c.edit -> 'state' ->> 'assumption')::bigint = v.assumption AND c.edit -> 'state' -> 'events' @> to_jsonb(e.id)
            ORDER BY c.id DESC LIMIT 1
        ) tc ON true
        WHERE e.company = @company AND v.assumption IS NOT NULL AND v.replaced_at IS NULL
        ORDER BY e.occurred_on DESC, e.id DESC
        """;

    internal Trigger ToTrigger() =>
        new(
            Assumption,
            Event,
            Title,
            OccurredOn,
            KebabCase.Parse<VerdictKind>(Verdict),
            Status is null
                ? TriggerOutcome.None
                : KebabCase.Parse<ProposalStatus>(Status) switch
                {
                    ProposalStatus.Waiting => TriggerOutcome.Waiting,
                    ProposalStatus.Accepted => TriggerOutcome.Accepted,
                    ProposalStatus.Rejected => TriggerOutcome.Rejected,
                    _ => throw new UnreachableException($"The proposal status {Status} has no outcome of an event: name it."),
                },
            State is null ? null : KebabCase.Parse<AssumptionState>(State)
        );
}
