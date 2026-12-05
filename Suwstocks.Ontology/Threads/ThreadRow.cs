using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Threads;

public sealed record ThreadRow(
    long Id,
    string Company,
    long? Assumption,
    bool AssumptionRemoved,
    string Title,
    string? ClosedAs,
    DateTime OpenedAt,
    bool Unread
)
{
    internal const string Columns = """
        t.id, t.company, t.assumption, coalesce(a.removed_at IS NOT NULL, false) AS AssumptionRemoved, t.title,
        t.closed_as AS ClosedAs, t.opened_at AS OpenedAt,
        (SELECT max(te.id) FROM thread_events te WHERE te.thread = t.id) > coalesce(m.up_to, 0) AS Unread
        FROM threads t
        LEFT JOIN assumptions a ON a.id = t.assumption
        LEFT JOIN read_marks m ON m.kind = 'thread' AND m.subject = t.id
        """;

    internal ThreadClosure? Closure => ClosedAs is null ? null : KebabCase.Parse<ThreadClosure>(ClosedAs);

    internal CompanyThread ToThread(IEnumerable<ThreadEntry> timeline) =>
        new(Id, Assumption, AssumptionRemoved, Title, Closure, new DateTimeOffset(OpenedAt), Unread, [.. timeline]);
}
