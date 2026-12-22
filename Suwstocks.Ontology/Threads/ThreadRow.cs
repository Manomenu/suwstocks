using System.Diagnostics;
using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Thesis;

namespace Suwstocks.Ontology.Threads;

public sealed record ThreadRow(
    long Id,
    string Company,
    long? Assumption,
    long? Proposal,
    bool AssumptionRemoved,
    string Title,
    string? ClosedAs,
    DateTime OpenedAt,
    bool Unread
)
{
    internal static readonly string ReadMarkJoin =
        $"LEFT JOIN read_marks m ON m.kind = '{KebabCase.Of(ReadingEntryKind.Thread)}' AND m.subject = t.id";

    private static readonly string IsNoise = $"""
        (t.assumption IS NULL AND EXISTS (SELECT 1 FROM verdicts nv
            WHERE nv.event = te.event AND nv.assumption IS NULL AND nv.replaced_at IS NULL AND nv.verdict = '{KebabCase.Of(
            VerdictKind.Noise
        )}'))
        """;

    internal static readonly string UnreadEntries =
        $"SELECT te.id, te.event, te.summary, te.added_at FROM thread_events te WHERE te.thread = t.id AND te.id > coalesce(m.up_to, 0) AND NOT {IsNoise}";

    internal static readonly string IsUnread = $"EXISTS ({UnreadEntries})";

    internal static readonly string Columns = $"""
        t.id, t.company, t.assumption, t.proposal, coalesce(a.removed_at IS NOT NULL, false) AS AssumptionRemoved, t.title,
        t.closed_as AS ClosedAs, t.opened_at AS OpenedAt, {IsUnread} AS Unread
        FROM threads t
        LEFT JOIN assumptions a ON a.id = t.assumption
        {ReadMarkJoin}
        """;

    internal ThreadClosure? Closure => ClosedAs is null ? null : KebabCase.Parse<ThreadClosure>(ClosedAs);

    private ThreadPin Pin =>
        (Assumption, Proposal) switch
        {
            ({ } assumption, null) => new AssumptionPin(assumption, AssumptionRemoved),
            (null, { } proposal) => new ProposalPin(proposal),
            _ => throw new UnreachableException($"The thread {Id} is pinned to not exactly one of an assumption and a proposal."),
        };

    internal CompanyThread ToThread(IEnumerable<ThreadEntry> timeline) =>
        new(Id, Pin, Title, Closure, new DateTimeOffset(OpenedAt), Unread, [.. timeline]);
}
