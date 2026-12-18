using Dapper;
using Npgsql;
using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Companies;

namespace Suwstocks.Ontology.Knowledge;

public sealed class KnowledgeStore(NpgsqlDataSource dataSource, TimeProvider clock)
{
    internal static readonly string Dependents = $"""
        SELECT DISTINCT f.id AS factor, ds.company
        FROM factors f
        JOIN observations d ON lower(d.text) = lower(f.name)
        JOIN slots ds ON ds.id = d.slot
        WHERE ds.indicator = ANY(@dependsOn) AND {AsOf.Known("d.recorded_at")}
        """;

    private static readonly string DependedFactors = $"SELECT dep.factor FROM ({Dependents}) dep WHERE dep.company = @company";

    private static readonly string Mine = $"(s.company = @company OR s.factor IN ({DependedFactors}))";

    private static readonly string SelectSlots = $"""
        SELECT s.id, s.indicator, coalesce(s.subject, f.name) AS subject, s.competitor, c.name AS CompetitorName,
            c.followed AS CompetitorFollowed, s.period
        FROM slots s LEFT JOIN companies c ON c.ticker = s.competitor LEFT JOIN factors f ON f.id = s.factor
        WHERE {Mine}
        ORDER BY s.id
        """;

    private static readonly string SelectObservations = $"""
        SELECT {ObservationRow.Columns}
        FROM observations o JOIN slots s ON s.id = o.slot
        WHERE {Mine} AND {AsOf.Known("o.recorded_at")}
        ORDER BY o.id
        """;

    private static readonly string SelectSources = $"""
        SELECT os.observation AS Backs, {SourceRow.Columns("os")}
        FROM observation_sources os
        JOIN {SourceRow.Sources} ON src.id = os.source
        JOIN observations o ON o.id = os.observation
        JOIN slots s ON s.id = o.slot
        WHERE {Mine} AND {AsOf.Known("os.added_at")}
        ORDER BY src.published_on, src.id
        """;

    private static readonly string SelectPromises = $"""
        SELECT {PromiseRow.Columns}
        FROM promises p LEFT JOIN factors f ON f.id = p.factor
        WHERE (p.company = @company OR p.factor IN ({DependedFactors})) AND {AsOf.Known("p.recorded_at")}
        ORDER BY p.deadline NULLS LAST, p.id
        """;

    private static readonly string SelectPromiseSources = $"""
        SELECT ps.promise AS Backs, {SourceRow.Columns("ps")}
        FROM promise_sources ps
        JOIN {SourceRow.Sources} ON src.id = ps.source
        JOIN promises p ON p.id = ps.promise
        WHERE (p.company = @company OR p.factor IN ({DependedFactors})) AND {AsOf.Known("ps.added_at")}
        ORDER BY src.published_on, src.id
        """;

    private static readonly string SelectCompetitorOf = $"""
        SELECT DISTINCT c.ticker, c.name, c.followed
        FROM slots s
        JOIN companies c ON c.ticker = s.company
        JOIN observations o ON o.slot = s.id
        WHERE s.competitor = @company AND {AsOf.Known("o.recorded_at")}
        ORDER BY c.ticker
        """;

    internal static readonly string[] DependsOn =
    [
        KebabCase.Of(Indicator.RevenueEngineDependsOn),
        KebabCase.Of(Indicator.CostLineDependsOn),
    ];

    public async Task<CompanyKnowledge> KnowledgeAsync(Ticker company, DateTimeOffset? asOf, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var parameters = new
        {
            company = company.Value,
            asOf = asOf?.ToUniversalTime(),
            dependsOn = DependsOn,
        };
        CommandDefinition Command(string sql)
        {
            return new(sql, parameters, cancellationToken: cancellationToken);
        }
        var slots = await connection.QueryAsync<SlotRow>(Command(SelectSlots));
        var observations = await connection.QueryAsync<ObservationRow>(Command(SelectObservations));
        var sources = await connection.QueryAsync<SourceRow>(Command(SelectSources));
        var competitorOf = await connection.QueryAsync<Company>(Command(SelectCompetitorOf));
        var promises = (await connection.QueryAsync<PromiseRow>(Command(SelectPromises))).ToList();
        var promiseSources = promises.Count == 0 ? [] : await connection.QueryAsync<SourceRow>(Command(SelectPromiseSources));
        var today = DateOnly.FromDateTime((asOf ?? clock.GetUtcNow()).UtcDateTime);
        return KnowledgeShape.Of(
            new KnowledgeRows([.. slots], [.. observations], [.. sources], [.. promises], [.. promiseSources]),
            [.. competitorOf],
            today
        );
    }

    internal static Task FactorForChangeAsync(ActionScope scope, string name, CancellationToken cancellationToken) =>
        scope.Connection.ExecuteAsync(
            scope.Command(
                """
                INSERT INTO factors (name) VALUES (@name)
                ON CONFLICT (lower(name)) DO NOTHING
                """,
                new { name },
                cancellationToken
            )
        );

    internal static Task<long?> FactorAsync(ActionScope scope, string company, string name, CancellationToken cancellationToken) =>
        scope.Connection.ExecuteScalarAsync<long?>(
            scope.Command(
                $"SELECT id FROM factors WHERE lower(name) = lower(@name) AND id IN ({DependedFactors})",
                new
                {
                    company,
                    name,
                    asOf = (DateTimeOffset?)null,
                    dependsOn = DependsOn,
                },
                cancellationToken
            )
        );

    internal static async Task<ActionOutcome<long>> AddSourceAsync(
        ActionScope scope,
        SourceInput source,
        bool evidenceNeeded,
        CancellationToken cancellationToken
    )
    {
        if ((evidenceNeeded || source.Evidence is not null) && string.IsNullOrWhiteSpace(source.Evidence?.Words))
        {
            return ActionOutcome<long>.Of(ActionRefusal.EvidenceMissing);
        }
        long? statement = null;
        if (source.Kind == SourceKind.Transcript)
        {
            if (await TranscriptStore.StatementOfAsync(scope, source.Url, cancellationToken) is not { } cited)
            {
                return ActionOutcome<long>.Of(ActionRefusal.StatementUnknown);
            }
            if (
                (evidenceNeeded || source.Evidence is not null)
                && (source.Evidence is not { Kind: EvidenceKind.Quote, Words: var quote } || !cited.Says(quote))
            )
            {
                return ActionOutcome<long>.Of(ActionRefusal.QuoteNotSaid);
            }
            statement = cited.Id;
        }
        long? consensus = null;
        if (source.Kind == SourceKind.Consensus)
        {
            if (await ConsensusStore.CopyOfAsync(scope, source.Url, cancellationToken) is not { } copy)
            {
                return ActionOutcome<long>.Of(ActionRefusal.ConsensusUnknown);
            }
            consensus = copy.Id;
        }
        var id = await scope.Connection.ExecuteScalarAsync<long>(
            scope.Command(
                """
                INSERT INTO sources (url, kind, title, published_on, statement, consensus)
                VALUES (@url, @kind, @title, @publishedOn, @statement, @consensus)
                ON CONFLICT (url) DO UPDATE SET
                    kind = CASE WHEN EXCLUDED.statement IS NULL AND EXCLUDED.consensus IS NULL THEN sources.kind ELSE EXCLUDED.kind END,
                    statement = COALESCE(EXCLUDED.statement, sources.statement),
                    consensus = COALESCE(EXCLUDED.consensus, sources.consensus)
                RETURNING id
                """,
                new
                {
                    url = source.Url.AbsoluteUri,
                    kind = KebabCase.Of(source.Kind),
                    title = source.Title.Trim(),
                    publishedOn = source.PublishedOn,
                    statement,
                    consensus,
                },
                cancellationToken
            )
        );
        return ActionOutcome<long>.Of(id);
    }

    internal static async Task<long> SlotForChangeAsync(ActionScope scope, SlotAddress address, CancellationToken cancellationToken)
    {
        var parameters = new
        {
            company = address.Owner.Company,
            factor = address.Owner.Factor,
            indicator = KebabCase.Of(address.Indicator),
            subject = address.Subject,
            competitor = address.Competitor,
            period = address.Period,
        };
        await scope.Connection.ExecuteAsync(
            scope.Command(
                """
                INSERT INTO slots (company, factor, indicator, subject, competitor, period)
                VALUES (@company, @factor, @indicator, @subject, @competitor, @period)
                ON CONFLICT DO NOTHING
                """,
                parameters,
                cancellationToken
            )
        );
        return await scope.Connection.QuerySingleAsync<long>(
            scope.Command(
                """
                SELECT id FROM slots
                WHERE company IS NOT DISTINCT FROM @company AND factor IS NOT DISTINCT FROM @factor AND indicator = @indicator
                    AND lower(subject) IS NOT DISTINCT FROM lower(@subject)
                    AND competitor IS NOT DISTINCT FROM @competitor
                    AND period IS NOT DISTINCT FROM @period
                FOR UPDATE
                """,
                parameters,
                cancellationToken
            )
        );
    }

    internal static async Task<IReadOnlyList<(ObservationRow Row, bool Primary)>> ClaimsAsync(
        ActionScope scope,
        long slot,
        CancellationToken cancellationToken
    )
    {
        var rows = await scope.Connection.QueryAsync<ObservationRow>(
            scope.Command(
                $"SELECT {ObservationRow.Columns} FROM observations o WHERE o.slot = @slot ORDER BY o.id",
                new { slot },
                cancellationToken
            )
        );
        var primary = (
            await scope.Connection.QueryAsync<long>(
                scope.Command(
                    """
                    SELECT DISTINCT os.observation
                    FROM observation_sources os JOIN sources src ON src.id = os.source JOIN observations o ON o.id = os.observation
                    WHERE o.slot = @slot AND src.kind <> ALL(@secondary)
                    """,
                    new { slot, secondary = Source.Secondary.Select(KebabCase.Of).ToArray() },
                    cancellationToken
                )
            )
        ).ToHashSet();
        return [.. rows.Select(row => (row, primary.Contains(row.Id)))];
    }

    internal static Task<long> AddObservationAsync(
        ActionScope scope,
        long slot,
        ObservationValue value,
        CancellationToken cancellationToken
    ) =>
        scope.Connection.ExecuteScalarAsync<long>(
            scope.Command(
                "INSERT INTO observations (slot, text, number, flag, stage, recorded_at) VALUES (@slot, @text, @number, @flag, @stage, @now) RETURNING id",
                new
                {
                    slot,
                    now = scope.Now,
                    text = (value as TextValue)?.Text,
                    number = (value as NumberValue)?.Number,
                    flag = (value as FlagValue)?.Flag,
                    stage = value is StageValue { Stage: var stage } ? KebabCase.Of(stage) : null,
                },
                cancellationToken
            )
        );

    internal static Task BackObservationAsync(
        ActionScope scope,
        long observation,
        long source,
        Evidence? evidence,
        CancellationToken cancellationToken
    ) =>
        scope.Connection.ExecuteAsync(
            scope.Command(
                """
                INSERT INTO observation_sources (observation, source, added_at, evidence_kind, evidence) VALUES (@observation, @source, @now, @kind, @words)
                ON CONFLICT (observation, source) DO UPDATE SET
                    evidence_kind = COALESCE(observation_sources.evidence_kind, EXCLUDED.evidence_kind),
                    evidence = COALESCE(observation_sources.evidence, EXCLUDED.evidence)
                """,
                new
                {
                    observation,
                    source,
                    now = scope.Now,
                    kind = evidence?.KindColumn,
                    words = evidence?.WordsColumn,
                },
                cancellationToken
            )
        );

    internal static async Task<bool> AllObservationsOfAsync(
        ActionScope scope,
        string company,
        IReadOnlyList<long> ids,
        CancellationToken cancellationToken
    ) =>
        ids.Count == 0
        || await scope.Connection.ExecuteScalarAsync<int>(
            scope.Command(
                $"SELECT count(*) FROM observations o JOIN slots s ON s.id = o.slot WHERE {Mine} AND o.id = ANY(@ids)",
                new
                {
                    company,
                    ids = ids.Distinct().ToArray(),
                    asOf = (DateTimeOffset?)null,
                    dependsOn = DependsOn,
                },
                cancellationToken
            )
        ) == ids.Distinct().Count();
}
