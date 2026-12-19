using System.Text.Json;
using Dapper;
using Npgsql;
using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Companies;

namespace Suwstocks.Ontology.Thesis;

public sealed class ThesisStore(NpgsqlDataSource dataSource)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private const string SelectThesis =
        "SELECT sentence, market_blind AS MarketBlind, no_thesis AS NoThesis FROM theses WHERE company = @company";

    private const string SelectCurrent =
        $"SELECT {AssumptionRow.Columns} WHERE a.company = @company AND a.removed_at IS NULL ORDER BY a.position, a.id";

    private static readonly string SelectWaiting = $"""
        SELECT tc.id, tc.proposed_at AS ProposedAt, tc.edit::text AS Edit, proposed.reason
        FROM thesis_changes tc {WaitingRow.ProposedReason}
        WHERE tc.company = @company AND tc.status = '{KebabCase.Of(ProposalStatus.Waiting)}' ORDER BY tc.id
        """;

    private const string ContentChange = "jsonb_typeof(edit -> 'state') IS DISTINCT FROM 'object'";

    private static readonly string SelectRethink = $"""
        SELECT c.followed AS Followed,
            (SELECT max(decided_at) FROM thesis_changes WHERE company = @company AND {ContentChange} AND status = '{KebabCase.Of(
            ProposalStatus.Accepted
        )}') AS LastChange
        FROM companies c WHERE c.ticker = @company
        """;

    private static readonly string SelectLooksBack = $"""
        SELECT NOT EXISTS (
            SELECT 1
            FROM research_runs r
            JOIN journal j ON j.company = r.company AND j.action = '{KebabCase.Of(ActionName.ResearchCompany)}'
                AND j.subject_kind = '{KebabCase.Of(JournalSubjectKind.ResearchRun)}' AND j.subject_id = r.id::text
            WHERE r.company = @company AND r.ended_at IS NOT NULL AND r.failure IS NULL
                AND j.at >= (SELECT min(c.decided_at) FROM thesis_changes c
                    WHERE c.company = @company AND {ContentChange} AND c.status = '{KebabCase.Of(ProposalStatus.Accepted)}')
        )
        """;

    private static readonly string SelectHistory = $"""
        SELECT j.id, j.at, j.actor, j.action, j.company, j.subject_kind AS SubjectKind, j.subject_id AS SubjectId, j.reason,
            tc.edit::text AS Edit, st.assumption AS StateOf, st.state AS State, a.claim AS StateClaim, st.event AS StateEvent, e.title AS EventTitle
        FROM journal j
        LEFT JOIN thesis_changes tc ON j.subject_kind = '{KebabCase.Of(JournalSubjectKind.ThesisChange)}' AND tc.id = j.subject_id::bigint
        LEFT JOIN assumption_states st ON j.subject_kind = '{KebabCase.Of(
            JournalSubjectKind.AssumptionState
        )}' AND st.id = j.subject_id::bigint
        LEFT JOIN assumptions a ON a.id = st.assumption
        LEFT JOIN events e ON e.id = st.event
        WHERE j.company = @company AND j.action NOT IN ('{KebabCase.Of(ActionName.MarkAsRead)}', '{KebabCase.Of(ActionName.MarkAsUnread)}')
            AND (tc.id IS NOT NULL OR st.id IS NOT NULL OR j.action = '{KebabCase.Of(ActionName.ReportNoThesis)}')
        ORDER BY j.id DESC
        """;

    public async Task<bool> LooksBackAsync(Ticker company, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.ExecuteScalarAsync<bool>(
            new CommandDefinition(SelectLooksBack, new { company = company.Value }, cancellationToken: cancellationToken)
        );
    }

    public async Task<CompanyThesis> ThesisAsync(Ticker company, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var parameters = new { company = company.Value };
        CommandDefinition Command(string sql)
        {
            return new(sql, parameters, cancellationToken: cancellationToken);
        }
        var thesis = await connection.QuerySingleOrDefaultAsync<ThesisRow>(Command(SelectThesis));
        var assumptions = (await connection.QueryAsync<AssumptionRow>(Command(SelectCurrent))).ToList();
        var waiting = await connection.QueryAsync<WaitingRow>(Command(SelectWaiting));
        var follow = await connection.QuerySingleOrDefaultAsync<RethinkRow>(Command(SelectRethink));
        var rethink =
            follow is { Followed: true }
            && assumptions.Any(one => one.CurrentState == AssumptionState.Broken && one.StateAt > (follow.LastChange ?? DateTime.MinValue));
        return new CompanyThesis(
            thesis?.Status ?? new NoThesisYet(),
            rethink,
            [.. assumptions.Select(one => one.ToAssumption())],
            [.. waiting.Select(row => new ThesisProposal(row.Id, new DateTimeOffset(row.ProposedAt), EditOf(row.Edit), row.Reason))]
        );
    }

    private static readonly string SelectRejected = $"""
        SELECT tc.id, tc.edit::text AS Edit, rj.reason,
            (SELECT min(t.id) FROM threads t WHERE t.proposal = tc.id) AS Thread
        FROM thesis_changes tc
        LEFT JOIN LATERAL (
            SELECT j.reason FROM journal j
            WHERE j.subject_kind = '{KebabCase.Of(JournalSubjectKind.ThesisChange)}' AND j.subject_id = tc.id::text
                AND j.action = '{KebabCase.Of(ActionName.RejectProposal)}'
            ORDER BY j.id DESC LIMIT 1
        ) rj ON true
        WHERE tc.company = @company AND tc.status = '{KebabCase.Of(ProposalStatus.Rejected)}'
        ORDER BY tc.id
        """;

    public async Task<IReadOnlyList<RejectedProposal>> RejectedAsync(Ticker company, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<RejectedRow>(
            new CommandDefinition(SelectRejected, new { company = company.Value }, cancellationToken: cancellationToken)
        );
        return [.. rows.Select(row => new RejectedProposal(row.Id, EditOf(row.Edit), row.Reason, row.Thread))];
    }

    public async Task<IReadOnlyList<ThesisHistoryEntry>> HistoryAsync(Ticker company, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<ThesisHistoryRow>(
            new CommandDefinition(SelectHistory, new { company = company.Value }, cancellationToken: cancellationToken)
        );
        return [.. rows.Select(row => row.ToEntry())];
    }

    internal static async Task<ThesisStatus> ThesisForChangeAsync(ActionScope scope, string company, CancellationToken cancellationToken) =>
        (
            await scope.Connection.QuerySingleOrDefaultAsync<ThesisRow>(
                scope.Command($"{SelectThesis} FOR UPDATE", new { company }, cancellationToken)
            )
        )?.Status
        ?? new NoThesisYet();

    internal static async Task<IReadOnlyList<AssumptionRow>> AssumptionsForChangeAsync(
        ActionScope scope,
        string company,
        CancellationToken cancellationToken
    ) =>
        [
            .. await scope.Connection.QueryAsync<AssumptionRow>(
                scope.Command($"{SelectCurrent} FOR UPDATE OF a", new { company }, cancellationToken)
            ),
        ];

    internal static Task<AssumptionRow?> AssumptionForChangeAsync(ActionScope scope, long id, CancellationToken cancellationToken) =>
        scope.Connection.QuerySingleOrDefaultAsync<AssumptionRow>(
            scope.Command(
                $"SELECT {AssumptionRow.Columns} WHERE a.id = @id AND a.removed_at IS NULL FOR UPDATE OF a",
                new { id },
                cancellationToken
            )
        );

    internal static Task SaveThesisAsync(ActionScope scope, string company, AcceptedThesis thesis, CancellationToken cancellationToken) =>
        SaveRowAsync(scope, company, new ThesisRow(thesis.Sentence, thesis.MarketBlind, NoThesis: null), cancellationToken);

    internal static Task SaveThesisAsync(ActionScope scope, string company, NoThesisSeen thesis, CancellationToken cancellationToken) =>
        SaveRowAsync(scope, company, new ThesisRow(Sentence: null, MarketBlind: null, thesis.Reason), cancellationToken);

    private static Task<int> SaveRowAsync(ActionScope scope, string company, ThesisRow thesis, CancellationToken cancellationToken) =>
        scope.Connection.ExecuteAsync(
            scope.Command(
                """
                INSERT INTO theses (company, sentence, market_blind, no_thesis) VALUES (@company, @Sentence, @MarketBlind, @NoThesis)
                ON CONFLICT (company) DO UPDATE SET sentence = EXCLUDED.sentence, market_blind = EXCLUDED.market_blind, no_thesis = EXCLUDED.no_thesis
                """,
                new
                {
                    company,
                    thesis.Sentence,
                    thesis.MarketBlind,
                    thesis.NoThesis,
                },
                cancellationToken
            )
        );

    internal static Task<long> AddAssumptionAsync(
        ActionScope scope,
        string company,
        int position,
        CheckedDraft draft,
        CancellationToken cancellationToken
    ) =>
        scope.Connection.ExecuteScalarAsync<long>(
            scope.Command(
                """
                INSERT INTO assumptions (company, position, kind, claim, indicator, subject, competitor, period, event_kind, threshold, horizon,
                    threshold_breaks, threshold_number, added_at)
                VALUES (@company, @position, @kind, @claim, @indicator, @subject, @competitor, @period, @eventKind, @threshold, @horizon,
                    @thresholdBreaks, @thresholdNumber, @now)
                RETURNING id
                """,
                DraftParameters(
                    draft,
                    new
                    {
                        company,
                        position,
                        now = scope.Now,
                    }
                ),
                cancellationToken
            )
        );

    internal static Task RewordAsync(ActionScope scope, long id, CheckedDraft draft, CancellationToken cancellationToken) =>
        scope.Connection.ExecuteAsync(
            scope.Command(
                """
                UPDATE assumptions SET kind = @kind, claim = @claim, indicator = @indicator, subject = @subject, competitor = @competitor,
                    period = @period, event_kind = @eventKind, threshold = @threshold, horizon = @horizon,
                    threshold_breaks = @thresholdBreaks, threshold_number = @thresholdNumber
                WHERE id = @id
                """,
                DraftParameters(draft, new { id }),
                cancellationToken
            )
        );

    private static DynamicParameters DraftParameters(CheckedDraft draft, object row)
    {
        var parameters = new DynamicParameters(row);
        parameters.AddDynamicParams(
            new
            {
                kind = KebabCase.Of(draft.Kind),
                claim = draft.Claim,
                indicator = draft.Watch.Indicator is { } indicator ? KebabCase.Of(indicator) : null,
                subject = draft.Watch.Subject,
                competitor = draft.Watch.Competitor,
                period = draft.Watch.Period,
                eventKind = draft.Watch.Event is { } kind ? KebabCase.Of(kind) : null,
                threshold = draft.Threshold,
                horizon = draft.Horizon,
                thresholdBreaks = draft.NumericThreshold?.Breaks is { } breaks ? KebabCase.Of(breaks) : null,
                thresholdNumber = draft.NumericThreshold?.Number,
            }
        );
        return parameters;
    }

    internal static Task RemoveAssumptionAsync(ActionScope scope, long id, CancellationToken cancellationToken) =>
        scope.Connection.ExecuteAsync(
            scope.Command("UPDATE assumptions SET removed_at = @now WHERE id = @id", new { id, now = scope.Now }, cancellationToken)
        );

    internal static Task<long> AddStateAsync(
        ActionScope scope,
        long assumption,
        AssumptionState state,
        long? @event,
        CancellationToken cancellationToken
    ) =>
        scope.Connection.ExecuteScalarAsync<long>(
            scope.Command(
                "INSERT INTO assumption_states (assumption, state, event, at) VALUES (@assumption, @state, @event, @now) RETURNING id",
                new
                {
                    assumption,
                    now = scope.Now,
                    state = KebabCase.Of(state),
                    @event,
                },
                cancellationToken
            )
        );

    internal static Task<long> AddChangeAsync(
        ActionScope scope,
        string company,
        ThesisEdit edit,
        ProposalStatus status,
        CancellationToken cancellationToken
    ) =>
        scope.Connection.ExecuteScalarAsync<long>(
            scope.Command(
                """
                INSERT INTO thesis_changes (company, edit, status, proposed_at, decided_at)
                VALUES (@company, CAST(@edit AS jsonb), @status, @now, CASE WHEN @waiting THEN NULL ELSE @now END)
                RETURNING id
                """,
                new
                {
                    company,
                    edit = JsonSerializer.Serialize(edit, Json),
                    status = KebabCase.Of(status),
                    waiting = status == ProposalStatus.Waiting,
                    now = scope.Now,
                },
                cancellationToken
            )
        );

    internal static Task ReviseAsync(ActionScope scope, long id, ThesisEdit edit, CancellationToken cancellationToken) =>
        scope.Connection.ExecuteAsync(
            scope.Command(
                "UPDATE thesis_changes SET edit = CAST(@edit AS jsonb) WHERE id = @id",
                new { id, edit = JsonSerializer.Serialize(edit, Json) },
                cancellationToken
            )
        );

    internal static async Task<(string Company, ThesisEdit Edit)?> WaitingForChangeAsync(
        ActionScope scope,
        long id,
        CancellationToken cancellationToken
    ) =>
        await scope.Connection.QuerySingleOrDefaultAsync<ProposalRow>(
            scope.Command(
                "SELECT company, edit::text AS Edit FROM thesis_changes WHERE id = @id AND status = @waiting FOR UPDATE",
                new { id, waiting = KebabCase.Of(ProposalStatus.Waiting) },
                cancellationToken
            )
        )
            is { } row
            ? (row.Company, EditOf(row.Edit))
            : null;

    internal static Task DecideAsync(
        ActionScope scope,
        long id,
        ProposalStatus status,
        ThesisEdit edit,
        CancellationToken cancellationToken
    ) =>
        scope.Connection.ExecuteAsync(
            scope.Command(
                "UPDATE thesis_changes SET status = @status, decided_at = @now, edit = CAST(@edit AS jsonb) WHERE id = @id",
                new
                {
                    id,
                    now = scope.Now,
                    status = KebabCase.Of(status),
                    edit = JsonSerializer.Serialize(edit, Json),
                },
                cancellationToken
            )
        );

    internal static Task AcceptSameStateAsync(ActionScope scope, StateEdit state, CancellationToken cancellationToken) =>
        scope.Connection.ExecuteAsync(
            scope.Command(
                """
                UPDATE thesis_changes SET status = @accepted, decided_at = @now
                WHERE status = @waiting AND (edit -> 'state' ->> 'assumption')::bigint = @assumption AND edit -> 'state' ->> 'state' = @state
                """,
                new
                {
                    accepted = KebabCase.Of(ProposalStatus.Accepted),
                    waiting = KebabCase.Of(ProposalStatus.Waiting),
                    now = scope.Now,
                    assumption = state.Assumption,
                    state = KebabCase.Of(state.State),
                },
                cancellationToken
            )
        );

    internal static async Task<(long Id, ThesisEdit Edit)?> WaitingStateAsync(
        ActionScope scope,
        long assumption,
        CancellationToken cancellationToken
    ) =>
        await scope.Connection.QueryFirstOrDefaultAsync<WaitingRow>(
            scope.Command(
                """
                SELECT id, proposed_at AS ProposedAt, edit::text AS Edit, NULL::text AS Reason FROM thesis_changes
                WHERE status = @waiting AND (edit -> 'state' ->> 'assumption')::bigint = @assumption
                ORDER BY id DESC LIMIT 1 FOR UPDATE
                """,
                new { assumption, waiting = KebabCase.Of(ProposalStatus.Waiting) },
                cancellationToken
            )
        )
            is { } row
            ? (row.Id, EditOf(row.Edit))
            : null;

    internal static Task<bool> DecidedOnAsync(ActionScope scope, long assumption, long observation, CancellationToken cancellationToken) =>
        scope.Connection.ExecuteScalarAsync<bool>(
            scope.Command(
                """
                SELECT EXISTS (SELECT 1 FROM thesis_changes
                    WHERE status <> @waiting AND (edit -> 'state' ->> 'assumption')::bigint = @assumption
                        AND (edit -> 'state' -> 'crossing' ->> 'observation')::bigint = @observation)
                """,
                new
                {
                    assumption,
                    observation,
                    waiting = KebabCase.Of(ProposalStatus.Waiting),
                },
                cancellationToken
            )
        );

    internal static Task MoveProposalThreadsAsync(
        ActionScope scope,
        long proposal,
        long assumption,
        IReadOnlyList<long> events,
        CancellationToken cancellationToken
    ) =>
        scope.Connection.ExecuteAsync(
            scope.Command(
                """
                UPDATE threads t SET assumption = @assumption, proposal = NULL
                WHERE t.proposal = @proposal AND EXISTS (SELECT 1 FROM thread_events te WHERE te.thread = t.id AND te.event = ANY(@events))
                """,
                new
                {
                    proposal,
                    assumption,
                    events = events.ToArray(),
                },
                cancellationToken
            )
        );

    internal static Task WithdrawAsync(ActionScope scope, long proposal, CancellationToken cancellationToken) =>
        scope.Connection.ExecuteAsync(
            scope.Command(
                """
                UPDATE threads SET proposal = NULL WHERE proposal = @proposal;
                DELETE FROM thesis_changes WHERE id = @proposal;
                """,
                new { proposal },
                cancellationToken
            )
        );

    internal static Task CloseProposalThreadsAsync(ActionScope scope, long proposal, CancellationToken cancellationToken) =>
        scope.Connection.ExecuteAsync(
            scope.Command(
                $"UPDATE threads SET closed_as = '{KebabCase.Of(ThreadClosure.Noise)}', closed_at = @now WHERE proposal = @proposal AND closed_as IS NULL",
                new { proposal, now = scope.Now },
                cancellationToken
            )
        );

    internal static ThesisEdit EditOf(string json) =>
        JsonSerializer.Deserialize<ThesisEdit>(json, Json) ?? throw new InvalidOperationException("A thesis change holds no edit.");
}
