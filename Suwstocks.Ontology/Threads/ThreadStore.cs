using System.Diagnostics;
using Dapper;
using Npgsql;
using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Companies;
using Suwstocks.Ontology.Knowledge;
using Suwstocks.Ontology.Thesis;

namespace Suwstocks.Ontology.Threads;

public sealed class ThreadStore(NpgsqlDataSource dataSource, ResearchStore research)
{
    private static readonly string SelectThreads = $"SELECT {ThreadRow.Columns} WHERE t.company = @company ORDER BY t.id DESC";

    private static string VerdictJoin(string @event) => $"""
        LEFT JOIN LATERAL (
            SELECT v.verdict FROM verdicts v
            WHERE v.event = {@event} AND v.replaced_at IS NULL AND (v.assumption = t.assumption OR v.assumption IS NULL)
            ORDER BY v.assumption NULLS LAST LIMIT 1
        ) v ON true
        """;

    private static readonly string SelectTimeline = $"""
        SELECT te.id, te.thread, e.id AS Event, e.title, e.kind, e.occurred_on AS OccurredOn, v.verdict, te.summary, j.actor AS By, te.added_at AS At
        FROM thread_events te
        JOIN threads t ON t.id = te.thread
        JOIN events e ON e.id = te.event
        JOIN journal j ON j.subject_kind = '{KebabCase.Of(JournalSubjectKind.ThreadEntry)}' AND j.subject_id = te.id::text
        {VerdictJoin("te.event")}
        WHERE t.company = @company
        ORDER BY e.occurred_on DESC, te.id DESC
        """;

    private const string SelectSources = """
        SELECT es.event AS Backs, src.id, src.url AS Location, src.kind, src.title, src.published_on AS PublishedOn
        FROM event_sources es JOIN sources src ON src.id = es.source JOIN events e ON e.id = es.event
        WHERE e.company = @company AND es.removed_at IS NULL
        ORDER BY src.published_on, src.id
        """;

    private static readonly string SelectVerdicts =
        $"SELECT {VerdictRow.Columns} WHERE e.company = @company ORDER BY e.occurred_on DESC, v.id DESC";

    private static readonly string SelectUnreadThreads = $"""
        SELECT t.id, t.company, c.name AS CompanyName, t.title, t.assumption, t.proposal, a.claim, st.state, latest.at,
            m.up_to IS NOT NULL AS ReadBefore, v.verdict, sources.count AS Sources
        FROM threads t
        JOIN companies c ON c.ticker = t.company
        LEFT JOIN assumptions a ON a.id = t.assumption
        LEFT JOIN LATERAL (SELECT s.state FROM assumption_states s WHERE s.assumption = t.assumption ORDER BY s.id DESC LIMIT 1) st ON true
        {ThreadRow.ReadMarkJoin}
        JOIN LATERAL (
            SELECT max(u.added_at) AS at, (array_agg(u.event ORDER BY u.id DESC))[1] AS event
            FROM ({ThreadRow.UnreadEntries}) u
        ) latest ON latest.event IS NOT NULL
        JOIN LATERAL (
            SELECT count(DISTINCT es.source)::int AS count
            FROM ({ThreadRow.UnreadEntries}) u JOIN event_sources es ON es.event = u.event AND es.removed_at IS NULL
        ) sources ON true
        {VerdictJoin("latest.event")}
        WHERE t.closed_as IS NULL AND a.removed_at IS NULL
        """;

    private static readonly string SelectUnreadChanges = $"""
        SELECT t.id AS Thread, u.summary FROM threads t {ThreadRow.ReadMarkJoin} CROSS JOIN LATERAL ({ThreadRow.UnreadEntries}) u
        WHERE t.closed_as IS NULL ORDER BY u.id
        """;

    private static readonly string SelectUnreadProposals = $"""
        SELECT tc.id, tc.company, c.name AS CompanyName, tc.proposed_at AS ProposedAt, tc.edit::text AS Edit
        FROM thesis_changes tc
        JOIN companies c ON c.ticker = tc.company
        LEFT JOIN read_marks m ON m.kind = '{KebabCase.Of(ReadingEntryKind.Proposal)}' AND m.subject = tc.id
        WHERE tc.status = '{KebabCase.Of(ProposalStatus.Waiting)}' AND m.subject IS NULL
        ORDER BY tc.id
        """;

    private static readonly VerdictKind[] Weighty = [VerdictKind.Pressures, VerdictKind.Breaks, VerdictKind.OutsideThesis];

    public async Task<CompanyThreads> ThreadsAsync(Ticker company, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var parameters = new { company = company.Value };
        CommandDefinition Command(string sql)
        {
            return new(sql, parameters, cancellationToken: cancellationToken);
        }
        var threads = await connection.QueryAsync<ThreadRow>(Command(SelectThreads));
        var sources = (await connection.QueryAsync<SourceRow>(Command(SelectSources))).ToLookup(row => row.Backs, row => row.ToSource());
        var timeline = (await connection.QueryAsync<ThreadEntryRow>(Command(SelectTimeline))).ToLookup(
            row => row.Thread,
            row => row.ToEntry(sources[row.Event])
        );
        var verdicts = await connection.QueryAsync<VerdictRow>(Command(SelectVerdicts));
        return new CompanyThreads([.. threads.Select(row => row.ToThread(timeline[row.Id]))], [.. verdicts.Select(row => row.ToVerdict())]);
    }

    public async Task<IReadOnlyList<ReadingEntry>> ReadingListAsync(CancellationToken cancellationToken)
    {
        var runs = await research.LatestAsync(cancellationToken);
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        CommandDefinition Command(string sql)
        {
            return new(sql, cancellationToken: cancellationToken);
        }
        var threads = (await connection.QueryAsync<UnreadThreadRow>(Command(SelectUnreadThreads))).ToList();
        var changes = (await connection.QueryAsync<(long Thread, string Summary)>(Command(SelectUnreadChanges))).ToLookup(
            row => row.Thread,
            row => row.Summary
        );
        var proposals = (await connection.QueryAsync<UnreadProposalRow>(Command(SelectUnreadProposals)))
            .Select(row => (row, proposal: new ThesisProposal(row.Id, new DateTimeOffset(row.ProposedAt), ThesisStore.EditOf(row.Edit))))
            .ToList();
        var readRuns = (
            await connection.QueryAsync<long>(
                Command($"SELECT subject FROM read_marks WHERE kind = '{KebabCase.Of(ReadingEntryKind.Research)}'")
            )
        ).ToHashSet();
        var names = (await connection.QueryAsync<Company>(Command("SELECT ticker, name, followed FROM companies"))).ToDictionary(
            one => one.Ticker,
            one => one.Name
        );

        var waiting = proposals.ToDictionary(one => one.row.Id, one => one.proposal);
        var attached = new Dictionary<long, ThesisProposal>();
        foreach (var row in threads)
        {
            if (row.Proposal is { } pinned && waiting.Remove(pinned, out var proposal))
            {
                attached[row.Id] = proposal;
            }
        }

        var entries = new List<(bool First, ReadingEntry Entry)>();
        entries.AddRange(
            threads.Select(row =>
            {
                var thread = row.ToThread([.. changes[row.Id]]);
                return (
                    attached.ContainsKey(row.Id) || (thread.Verdict is { } verdict && Weighty.Contains(verdict)),
                    new ReadingEntry(
                        ReadingEntryKind.Thread,
                        row.Id,
                        row.Company,
                        row.CompanyName,
                        new DateTimeOffset(row.At),
                        thread,
                        attached.GetValueOrDefault(row.Id),
                        null
                    )
                );
            })
        );
        entries.AddRange(
            proposals
                .Where(one => !attached.ContainsValue(one.proposal))
                .Select(one =>
                    (
                        true,
                        new ReadingEntry(
                            ReadingEntryKind.Proposal,
                            one.row.Id,
                            one.row.Company,
                            one.row.CompanyName,
                            one.proposal.ProposedAt,
                            null,
                            one.proposal,
                            null
                        )
                    )
                )
        );
        entries.AddRange(
            runs.Where(run =>
                    run is { State: not ResearchState.Running, EndedAt: not null }
                    && run.StartedBy != Actor.MorningRun
                    && !readRuns.Contains(run.Id)
                )
                .Select(run =>
                    (
                        false,
                        new ReadingEntry(
                            ReadingEntryKind.Research,
                            run.Id,
                            run.Ticker,
                            names.GetValueOrDefault(run.Ticker, run.Ticker),
                            run.EndedAt ?? run.StartedAt,
                            null,
                            null,
                            run
                        )
                    )
                )
        );
        return [.. entries.OrderByDescending(one => one.First).ThenByDescending(one => one.Entry.At).Select(one => one.Entry)];
    }

    internal static Task<CurrentVerdict?> CurrentVerdictAsync(
        ActionScope scope,
        long @event,
        long? assumption,
        CancellationToken cancellationToken
    ) =>
        scope.Connection.QuerySingleOrDefaultAsync<CurrentVerdict>(
            scope.Command(
                """
                SELECT verdict, state_change AS StateChange, state_before AS StateBefore FROM verdicts
                WHERE event = @event AND assumption IS NOT DISTINCT FROM @assumption AND replaced_at IS NULL
                FOR UPDATE
                """,
                new { @event, assumption },
                cancellationToken
            )
        );

    internal static async Task<long> ReplaceVerdictAsync(
        ActionScope scope,
        long @event,
        long? assumption,
        VerdictKind verdict,
        VerdictStateChange? stateChange,
        CancellationToken cancellationToken
    )
    {
        var parameters = new
        {
            @event,
            assumption,
            verdict = KebabCase.Of(verdict),
            stateChange = stateChange?.Change,
            stateBefore = stateChange is null ? null : KebabCase.Of(stateChange.Before),
        };
        await scope.Connection.ExecuteAsync(
            scope.Command(
                """
                UPDATE verdicts SET replaced_at = now()
                WHERE event = @event AND assumption IS NOT DISTINCT FROM @assumption AND replaced_at IS NULL
                """,
                parameters,
                cancellationToken
            )
        );
        return await scope.Connection.ExecuteScalarAsync<long>(
            scope.Command(
                """
                INSERT INTO verdicts (event, assumption, verdict, state_change, state_before)
                VALUES (@event, @assumption, @verdict, @stateChange, @stateBefore) RETURNING id
                """,
                parameters,
                cancellationToken
            )
        );
    }

    internal static Task<ThreadToChange?> ThreadForChangeAsync(ActionScope scope, long id, CancellationToken cancellationToken) =>
        scope.Connection.QuerySingleOrDefaultAsync<ThreadToChange>(
            scope.Command(
                "SELECT id, company, assumption, closed_as AS ClosedAs FROM threads WHERE id = @id FOR UPDATE",
                new { id },
                cancellationToken
            )
        );

    internal static async Task<ActionRefusal?> CannotFollowAsync(
        ActionScope scope,
        long @event,
        long? assumption,
        CancellationToken cancellationToken
    )
    {
        if ((await CurrentVerdictAsync(scope, @event, assumption, cancellationToken))?.Kind is null or VerdictKind.Noise)
        {
            return ActionRefusal.VerdictMissing;
        }
        var followed = await scope.Connection.ExecuteScalarAsync<bool>(
            scope.Command(
                """
                SELECT EXISTS (SELECT 1 FROM thread_events te JOIN threads t ON t.id = te.thread
                    WHERE te.event = @event AND t.assumption IS NOT DISTINCT FROM @assumption)
                """,
                new { @event, assumption },
                cancellationToken
            )
        );
        return followed ? ActionRefusal.EventInThread : null;
    }

    internal static Task<long> OpenAsync(
        ActionScope scope,
        string company,
        long? assumption,
        long? proposal,
        string title,
        CancellationToken cancellationToken
    ) =>
        scope.Connection.ExecuteScalarAsync<long>(
            scope.Command(
                "INSERT INTO threads (company, assumption, proposal, title) VALUES (@company, @assumption, @proposal, @title) RETURNING id",
                new
                {
                    company,
                    assumption,
                    proposal,
                    title,
                },
                cancellationToken
            )
        );

    internal static Task<long?> WaitingProposalOfAsync(ActionScope scope, long @event, CancellationToken cancellationToken) =>
        scope.Connection.ExecuteScalarAsync<long?>(
            scope.Command(
                $"""
                SELECT max(tc.id) FROM thesis_changes tc
                CROSS JOIN LATERAL jsonb_array_elements(tc.edit -> 'assumptions') a
                CROSS JOIN LATERAL jsonb_array_elements(a -> 'events') e
                WHERE tc.status = '{KebabCase.Of(ProposalStatus.Waiting)}' AND a ->> 'change' = '{KebabCase.Of(
                    AssumptionChangeKind.Add
                )}' AND e::bigint = @event
                """,
                new { @event },
                cancellationToken
            )
        );

    internal static Task<long> AddEventAsync(
        ActionScope scope,
        long thread,
        long @event,
        string summary,
        CancellationToken cancellationToken
    ) =>
        scope.Connection.ExecuteScalarAsync<long>(
            scope.Command(
                "INSERT INTO thread_events (thread, event, summary) VALUES (@thread, @event, @summary) RETURNING id",
                new
                {
                    thread,
                    @event,
                    summary,
                },
                cancellationToken
            )
        );

    internal static Task CloseAsync(ActionScope scope, long thread, ThreadClosure? closure, CancellationToken cancellationToken) =>
        scope.Connection.ExecuteAsync(
            scope.Command(
                """
                UPDATE threads SET closed_as = @closure, closed_at = CASE WHEN @closure::text IS NULL THEN NULL ELSE now() END
                WHERE id = @thread
                """,
                new { thread, closure = closure is { } known ? KebabCase.Of(known) : null },
                cancellationToken
            )
        );

    internal static Task<MarkTarget?> MarkTargetAsync(
        ActionScope scope,
        ReadingEntryKind kind,
        long id,
        CancellationToken cancellationToken
    ) =>
        scope.Connection.QuerySingleOrDefaultAsync<MarkTarget>(
            scope.Command(
                kind switch
                {
                    ReadingEntryKind.Thread =>
                        "SELECT t.company, max(te.id) AS UpTo, t.proposal FROM threads t JOIN thread_events te ON te.thread = t.id WHERE t.id = @id GROUP BY t.company, t.proposal",
                    ReadingEntryKind.Proposal => "SELECT company, id AS UpTo, NULL::bigint AS Proposal FROM thesis_changes WHERE id = @id",
                    ReadingEntryKind.Research =>
                        "SELECT company, id AS UpTo, NULL::bigint AS Proposal FROM research_runs WHERE id = @id AND ended_at IS NOT NULL",
                    _ => throw new UnreachableException($"The reading entry kind {kind} has no subject."),
                },
                new { id },
                cancellationToken
            )
        );

    internal static Task MarkAsync(ActionScope scope, ReadingEntryKind kind, long id, long? upTo, CancellationToken cancellationToken) =>
        scope.Connection.ExecuteAsync(
            scope.Command(
                upTo is null
                    ? "DELETE FROM read_marks WHERE kind = @kind AND subject = @id"
                    : """
                    INSERT INTO read_marks (kind, subject, up_to) VALUES (@kind, @id, @upTo)
                    ON CONFLICT (kind, subject) DO UPDATE SET up_to = EXCLUDED.up_to
                    """,
                new
                {
                    kind = KebabCase.Of(kind),
                    id,
                    upTo,
                },
                cancellationToken
            )
        );
}
