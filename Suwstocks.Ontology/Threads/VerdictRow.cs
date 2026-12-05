using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Threads;

public sealed record VerdictRow(
    long Id,
    long Event,
    string EventTitle,
    long? Assumption,
    string Verdict,
    string? Reason,
    string By,
    DateTime At
)
{
    internal static readonly string Columns = $"""
        v.id, v.event, e.title AS EventTitle, v.assumption, v.verdict, j.reason, j.actor AS By, v.at
        FROM verdicts v
        JOIN events e ON e.id = v.event
        JOIN journal j ON j.subject_kind = '{KebabCase.Of(JournalSubjectKind.Verdict)}' AND j.subject_id = v.id::text
        """;

    internal Verdict ToVerdict() =>
        new(
            Id,
            Event,
            EventTitle,
            Assumption,
            KebabCase.Parse<VerdictKind>(Verdict),
            Reason,
            KebabCase.Parse<Actor>(By),
            new DateTimeOffset(At)
        );
}
