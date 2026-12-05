using Dapper;
using Npgsql;
using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Companies;

namespace Suwstocks.Ontology.Knowledge;

public sealed class EventStore(NpgsqlDataSource dataSource)
{
    private const string Columns = "e.id, e.company, e.kind, e.title, e.occurred_on AS OccurredOn";

    public async Task<IReadOnlyList<CompanyEvent>> EventsAsync(Ticker company, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var parameters = new { company = company.Value };
        var events = await connection.QueryAsync<EventRow>(
            new CommandDefinition(
                $"SELECT {Columns} FROM events e WHERE e.company = @company AND e.merged_into IS NULL ORDER BY e.occurred_on DESC, e.id DESC",
                parameters,
                cancellationToken: cancellationToken
            )
        );
        var sources = (
            await connection.QueryAsync<SourceRow>(
                new CommandDefinition(
                    $"""
                    SELECT es.event AS Backs, {SourceRow.Columns}
                    FROM event_sources es JOIN sources src ON src.id = es.source JOIN events e ON e.id = es.event
                    WHERE e.company = @company AND e.merged_into IS NULL
                    ORDER BY src.published_on, src.id
                    """,
                    parameters,
                    cancellationToken: cancellationToken
                )
            )
        ).ToLookup(row => row.Backs, row => row.ToSource());
        return
        [
            .. events.Select(row => new CompanyEvent(
                row.Id,
                KebabCase.Parse<EventKind>(row.Kind),
                row.Title,
                row.OccurredOn,
                Confirmed: sources[row.Id].Any(source => source.Primary),
                [.. sources[row.Id]]
            )),
        ];
    }

    internal static Task<long> AddAsync(
        ActionScope scope,
        string company,
        EventKind kind,
        string title,
        DateOnly occurredOn,
        CancellationToken cancellationToken
    ) =>
        scope.Connection.ExecuteScalarAsync<long>(
            scope.Command(
                "INSERT INTO events (company, kind, title, occurred_on) VALUES (@company, @kind, @title, @occurredOn) RETURNING id",
                new
                {
                    company,
                    kind = KebabCase.Of(kind),
                    title,
                    occurredOn,
                },
                cancellationToken
            )
        );

    internal static Task BackAsync(ActionScope scope, long @event, long source, CancellationToken cancellationToken) =>
        scope.Connection.ExecuteAsync(
            scope.Command(
                "INSERT INTO event_sources (event, source) VALUES (@event, @source) ON CONFLICT DO NOTHING",
                new { @event, source },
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
                SELECT e.id FROM events e JOIN event_sources es ON es.event = e.id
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
                scope.Command("SELECT source FROM event_sources WHERE event = @event", new { @event }, cancellationToken)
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
                INSERT INTO event_sources (event, source)
                SELECT @to, source FROM event_sources WHERE event = @from AND source = ANY(@sources)
                ON CONFLICT DO NOTHING;
                DELETE FROM event_sources WHERE event = @from AND source = ANY(@sources);
                """,
                new
                {
                    from,
                    to,
                    sources = sources.ToArray(),
                },
                cancellationToken
            )
        );

    internal static Task MergeAsync(ActionScope scope, long merged, long into, CancellationToken cancellationToken) =>
        scope.Connection.ExecuteAsync(
            scope.Command(
                "UPDATE events SET merged_into = @into WHERE id = @merged OR merged_into = @merged",
                new { merged, into },
                cancellationToken
            )
        );
}
