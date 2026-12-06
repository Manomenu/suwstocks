using Dapper;
using Npgsql;
using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Companies;

public sealed class ResearchStore(NpgsqlDataSource dataSource)
{
    private static readonly string SelectLatest = $"""
        SELECT DISTINCT ON (r.company)
            r.id, r.company, j.at AS StartedAt, j.actor AS StartedBy, r.ended_at AS EndedAt, r.failure, r.facts, r.events, r.documents, r.news, r.searches,
            EXISTS (SELECT 1 FROM research_runs e WHERE e.company = r.company AND e.ended_at IS NOT NULL) AS EverEnded,
            r.back_days AS BackDays,
            (SELECT count(*) FILTER (WHERE t.closed_at IS NULL) FROM threads t
                WHERE t.company = r.company AND t.opened_at >= j.at AND t.opened_at <= r.ended_at)::int AS OpenThreads,
            (SELECT count(*) FILTER (WHERE t.closed_at IS NOT NULL) FROM threads t
                WHERE t.company = r.company AND t.opened_at >= j.at AND t.opened_at <= r.ended_at)::int AS ClosedThreads
        FROM research_runs r
        JOIN journal j ON j.company = r.company AND j.action = '{KebabCase.Of(ActionName.ResearchCompany)}'
            AND j.subject_kind = '{KebabCase.Of(JournalSubjectKind.ResearchRun)}' AND j.subject_id = r.id::text
        ORDER BY r.company, r.id DESC
        """;

    private static readonly string SelectFollowed = $"""
        SELECT c.ticker, c.name,
            max(r.ended_at) FILTER (WHERE r.failure IS NULL) AS CheckedAt,
            max(j.at) AS StartedAt
        FROM companies c
        LEFT JOIN research_runs r ON r.company = c.ticker
        LEFT JOIN journal j ON j.company = r.company AND j.action = '{KebabCase.Of(ActionName.ResearchCompany)}'
            AND j.subject_kind = '{KebabCase.Of(JournalSubjectKind.ResearchRun)}' AND j.subject_id = r.id::text
        WHERE c.followed
        GROUP BY c.ticker, c.name
        ORDER BY c.ticker
        """;

    public async Task<IReadOnlyList<FollowedResearch>> FollowedAsync(CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<FollowedResearchRow>(
            new CommandDefinition(SelectFollowed, cancellationToken: cancellationToken)
        );
        return [.. rows.Select(row => row.ToFollowed())];
    }

    public async Task<int> SearchesOnAsync(DateOnly day, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.ExecuteScalarAsync<int>(
            new CommandDefinition(
                $"""
                SELECT coalesce(sum(r.searches), 0)::int
                FROM research_runs r
                JOIN journal j ON j.company = r.company AND j.action = '{KebabCase.Of(ActionName.ResearchCompany)}'
                    AND j.subject_kind = '{KebabCase.Of(JournalSubjectKind.ResearchRun)}' AND j.subject_id = r.id::text
                WHERE (j.at AT TIME ZONE 'UTC')::date = @day
                """,
                new { day },
                cancellationToken: cancellationToken
            )
        );
    }

    public async Task<IReadOnlyList<ResearchRun>> LatestAsync(CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var rows = (
            await connection.QueryAsync<ResearchRunRow>(new CommandDefinition(SelectLatest, cancellationToken: cancellationToken))
        ).ToList();
        var questions = (
            await connection.QueryAsync<ResearchQuestionRow>(
                new CommandDefinition(
                    "SELECT run, position, kind, subject, found, answer FROM research_questions WHERE run = ANY(@runs) ORDER BY run, position",
                    new { runs = rows.Select(row => row.Id).ToArray() },
                    cancellationToken: cancellationToken
                )
            )
        ).ToLookup(row => row.Run, row => row.ToAnswer());
        return [.. rows.Select(row => row.ToRun([.. questions[row.Id]]))];
    }

    internal static Task<long?> StartAsync(ActionScope scope, Ticker company, CancellationToken cancellationToken) =>
        scope.Connection.ExecuteScalarAsync<long?>(
            scope.Command(
                "INSERT INTO research_runs (company) VALUES (@company) ON CONFLICT DO NOTHING RETURNING id",
                new { company = company.Value },
                cancellationToken
            )
        );

    internal static async Task<string?> EndAsync(ActionScope scope, FinishResearchInput input, CancellationToken cancellationToken)
    {
        var company = await scope.Connection.ExecuteScalarAsync<string?>(
            scope.Command(
                """
                UPDATE research_runs
                SET ended_at = now(), failure = @failure, facts = @facts, events = @events, documents = @documents, back_days = @backDays, news = @news, searches = @searches
                WHERE id = @run AND ended_at IS NULL
                RETURNING company
                """,
                new
                {
                    run = input.Run,
                    failure = input.Failure is { } failure ? KebabCase.Of(failure) : null,
                    facts = input.Facts,
                    events = input.Events,
                    documents = input.Documents,
                    news = input.News,
                    searches = input.Searches,
                    backDays = input.BackDays,
                },
                cancellationToken
            )
        );
        if (company is null)
        {
            return null;
        }
        await scope.Connection.ExecuteAsync(
            scope.Command(
                """
                INSERT INTO research_questions (run, position, kind, subject, found, answer)
                VALUES (@run, @position, @kind, @subject, @found, @answer)
                """,
                (input.Answers ?? [])
                    .Select(
                        (answer, position) =>
                            new
                            {
                                run = input.Run,
                                position,
                                kind = KebabCase.Of(answer.Kind),
                                subject = answer.Subject,
                                found = answer.Found,
                                answer = answer.Answer,
                            }
                    )
                    .ToList(),
                cancellationToken
            )
        );
        return company;
    }
}
