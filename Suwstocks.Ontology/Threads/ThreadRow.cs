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
    internal static readonly string ReadMarkJoin =
        $"LEFT JOIN read_marks m ON m.kind = '{KebabCase.Of(ReadingEntryKind.Thread)}' AND m.subject = t.id";

    internal const string IsUnread = "(SELECT max(te.id) FROM thread_events te WHERE te.thread = t.id) > coalesce(m.up_to, 0)";

    internal static readonly string Columns = $"""
        t.id, t.company, t.assumption, coalesce(a.removed_at IS NOT NULL, false) AS AssumptionRemoved, t.title,
        t.closed_as AS ClosedAs, t.opened_at AS OpenedAt, {IsUnread} AS Unread
        FROM threads t
        LEFT JOIN assumptions a ON a.id = t.assumption
        {ReadMarkJoin}
        """;

    internal ThreadClosure? Closure => ClosedAs is null ? null : KebabCase.Parse<ThreadClosure>(ClosedAs);

    internal CompanyThread ToThread(IEnumerable<ThreadEntry> timeline) =>
        new(Id, Assumption, AssumptionRemoved, Title, Closure, new DateTimeOffset(OpenedAt), Unread, [.. timeline]);
}
