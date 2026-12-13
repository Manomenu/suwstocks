using Dapper;
using Npgsql;
using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Companies;

namespace Suwstocks.Ontology.Knowledge;

public sealed class EventStore(NpgsqlDataSource dataSource)
{
    private const string Columns = "e.id, e.company, e.kind, e.title, e.occurred_on AS OccurredOn, e.cause AS Cause";

    private static readonly string SelectEvents = $"""
        SELECT e.id, e.company, e.kind, e.title, e.occurred_on AS OccurredOn,
            (SELECT CASE WHEN {AsOf.Holds(
            "c.recorded_at",
            "c.merged_at"
        )} THEN c.id ELSE c.merged_into END FROM events c WHERE c.id = e.cause) AS Cause,
            CASE WHEN {AsOf.Known("e.merged_at")} THEN e.merged_at END AS MergedAt
        FROM events e
        WHERE e.company = @company AND {AsOf.Known("e.recorded_at")}
        ORDER BY e.occurred_on DESC, e.id DESC
        """;

    private static readonly string SelectSources = $"""
        SELECT es.event AS Backs, {SourceRow.Columns("es")}
        FROM event_sources es JOIN {SourceRow.Sources} ON src.id = es.source JOIN events e ON e.id = es.event
        WHERE e.company = @company AND {AsOf.Holds("es.added_at", "es.removed_at")}
        ORDER BY src.published_on, src.id
        """;

    private static readonly string SelectTrades = $"""
        SELECT {InsiderTradeRow.Columns}
        FROM insider_trades t JOIN events e ON e.id = t.event
        WHERE e.company = @company AND {AsOf.Known("e.recorded_at")}
        """;

    public async Task<IReadOnlyList<CompanyEvent>> EventsAsync(Ticker company, DateTimeOffset? asOf, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var parameters = new { company = company.Value, asOf = asOf?.ToUniversalTime() };
        var events = await connection.QueryAsync<ListedEventRow>(
            new CommandDefinition(SelectEvents, parameters, cancellationToken: cancellationToken)
        );
        var sources = (
            await connection.QueryAsync<SourceRow>(new CommandDefinition(SelectSources, parameters, cancellationToken: cancellationToken))
        ).ToLookup(row => row.Backs, row => row.ToSource());
        var trades = (
            await connection.QueryAsync<InsiderTradeRow>(
                new CommandDefinition(SelectTrades, parameters, cancellationToken: cancellationToken)
            )
        ).ToDictionary(row => row.Event, row => row.ToTrade());
        return
        [
            .. events.Select(row => new CompanyEvent(
                row.Id,
                KebabCase.Parse<EventKind>(row.Kind),
                row.Title,
                row.OccurredOn,
                row.Cause,
                [.. sources[row.Id]],
                row.MergedAt is { } merged ? new DateTimeOffset(merged) : null,
                trades.GetValueOrDefault(row.Id)
            )),
        ];
    }

    internal static Task<long> AddAsync(
        ActionScope scope,
        string company,
        EventKind kind,
        string title,
        DateOnly occurredOn,
        long? cause,
        CancellationToken cancellationToken
    ) =>
        scope.Connection.ExecuteScalarAsync<long>(
            scope.Command(
                "INSERT INTO events (company, kind, title, occurred_on, cause, recorded_at) VALUES (@company, @kind, @title, @occurredOn, @cause, @now) RETURNING id",
                new
                {
                    company,
                    now = scope.Now,
                    kind = KebabCase.Of(kind),
                    title,
                    occurredOn,
                    cause,
                },
                cancellationToken
            )
        );

    internal static Task<long?> TradeRecordedAsync(
        ActionScope scope,
        string accession,
        TradeDirection direction,
        CancellationToken cancellationToken
    ) =>
        scope.Connection.QueryFirstOrDefaultAsync<long?>(
            scope.Command(
                "SELECT event FROM insider_trades WHERE accession = @accession AND direction = @direction",
                new { accession, direction = KebabCase.Of(direction) },
                cancellationToken
            )
        );

    internal static Task AddTradeAsync(
        ActionScope scope,
        long @event,
        RecordInsiderTradeInput trade,
        CancellationToken cancellationToken
    ) =>
        scope.Connection.ExecuteAsync(
            scope.Command(
                """
                INSERT INTO insider_trades (event, accession, insider, role, officer_title, direction, shares, price)
                VALUES (@event, @accession, @insider, @role, @officerTitle, @direction, @shares, @price)
                """,
                new
                {
                    @event,
                    accession = trade.Accession.Trim(),
                    insider = trade.Insider.Trim(),
                    role = KebabCase.Of(trade.Role),
                    officerTitle = trade.OfficerTitle?.Trim() is { Length: > 0 } title ? title : null,
                    direction = KebabCase.Of(trade.Direction),
                    shares = trade.Shares,
                    price = trade.Price,
                },
                cancellationToken
            )
        );

    internal static Task BackAsync(ActionScope scope, long @event, long source, Evidence? evidence, CancellationToken cancellationToken) =>
        scope.Connection.ExecuteAsync(
            scope.Command(
                """
                INSERT INTO event_sources (event, source, added_at, evidence_kind, evidence) VALUES (@event, @source, @now, @kind, @words)
                ON CONFLICT (event, source) WHERE removed_at IS NULL DO UPDATE SET
                    evidence_kind = COALESCE(event_sources.evidence_kind, EXCLUDED.evidence_kind),
                    evidence = COALESCE(event_sources.evidence, EXCLUDED.evidence)
                """,
                new
                {
                    @event,
                    source,
                    now = scope.Now,
                    kind = evidence?.KindColumn,
                    words = evidence?.WordsColumn,
                },
                cancellationToken
            )
        );

    internal static Task<EventRow?> FindForChangeAsync(ActionScope scope, long id, CancellationToken cancellationToken) =>
        scope.Connection.QuerySingleOrDefaultAsync<EventRow>(
            scope.Command(
                $"SELECT {Columns} FROM events e WHERE e.id = @id AND e.merged_into IS NULL FOR UPDATE",
                new { id },
                cancellationToken
            )
        );

    internal static Task<long?> BackedByAsync(
        ActionScope scope,
        string company,
        long source,
        EventKind? kind,
        DateOnly? occurredOn,
        CancellationToken cancellationToken
    ) =>
        scope.Connection.QueryFirstOrDefaultAsync<long?>(
            scope.Command(
                """
                SELECT e.id FROM events e JOIN event_sources es ON es.event = e.id AND es.removed_at IS NULL
                WHERE e.company = @company AND e.merged_into IS NULL AND es.source = @source
                  AND (@kind::text IS NULL OR e.kind = @kind) AND (@occurredOn::date IS NULL OR e.occurred_on = @occurredOn)
                ORDER BY e.id
                """,
                new
                {
                    company,
                    source,
                    kind = kind is { } known ? KebabCase.Of(known) : null,
                    occurredOn,
                },
                cancellationToken
            )
        );

    internal static Task<long?> LeaderChangeAsync(ActionScope scope, string company, string leader, CancellationToken cancellationToken) =>
        scope.Connection.QueryFirstOrDefaultAsync<long?>(
            scope.Command(
                """
                SELECT e.id FROM events e
                WHERE e.company = @company AND e.merged_into IS NULL AND e.kind = @kind AND e.title = @leader
                ORDER BY e.id DESC
                """,
                new
                {
                    company,
                    kind = KebabCase.Of(EventKind.ManagementChange),
                    leader,
                },
                cancellationToken
            )
        );

    internal static async Task<IReadOnlyList<long>> SourcesOfAsync(ActionScope scope, long @event, CancellationToken cancellationToken) =>
        [
            .. await scope.Connection.QueryAsync<long>(
                scope.Command(
                    "SELECT source FROM event_sources WHERE event = @event AND removed_at IS NULL",
                    new { @event },
                    cancellationToken
                )
            ),
        ];

    internal static Task MoveSourcesAsync(
        ActionScope scope,
        long from,
        long to,
        IReadOnlyList<long> sources,
        CancellationToken cancellationToken
    ) =>
        scope.Connection.ExecuteAsync(
            scope.Command(
                """
                INSERT INTO event_sources (event, source, added_at, evidence_kind, evidence)
                SELECT @to, source, @now, evidence_kind, evidence FROM event_sources WHERE event = @from AND removed_at IS NULL AND source = ANY(@sources)
                ON CONFLICT (event, source) WHERE removed_at IS NULL DO UPDATE SET
                    evidence_kind = COALESCE(event_sources.evidence_kind, EXCLUDED.evidence_kind),
                    evidence = COALESCE(event_sources.evidence, EXCLUDED.evidence);
                UPDATE event_sources SET removed_at = @now WHERE event = @from AND removed_at IS NULL AND source = ANY(@sources);
                """,
                new
                {
                    from,
                    to,
                    sources = sources.ToArray(),
                    now = scope.Now,
                },
                cancellationToken
            )
        );

    internal static Task MergeAsync(ActionScope scope, long merged, long into, CancellationToken cancellationToken) =>
        scope.Connection.ExecuteAsync(
            scope.Command(
                "UPDATE events SET merged_into = @into, merged_at = coalesce(merged_at, @now) WHERE id = @merged OR merged_into = @merged",
                new
                {
                    merged,
                    into,
                    now = scope.Now,
                },
                cancellationToken
            )
        );

    internal static async Task<bool> AllEventsOfAsync(
        ActionScope scope,
        string company,
        IReadOnlyList<long> ids,
        CancellationToken cancellationToken
    ) =>
        ids.Count == 0
        || await scope.Connection.ExecuteScalarAsync<int>(
            scope.Command(
                "SELECT count(*) FROM events WHERE company = @company AND id = ANY(@ids)",
                new { company, ids = ids.Distinct().ToArray() },
                cancellationToken
            )
        ) == ids.Distinct().Count();
}
