using Dapper;
using Npgsql;
using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Companies;

namespace Suwstocks.Ontology.Knowledge;

public sealed class TranscriptStore(NpgsqlDataSource dataSource)
{
    public async Task<Transcript?> TranscriptAsync(Ticker company, string quarter, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var rows = (
            await connection.QueryAsync<TranscriptStatementRow>(
                new CommandDefinition(
                    """
                    SELECT tr.url AS Location, st.number, st.speaker, st.role, st.words
                    FROM transcripts tr JOIN transcript_statements st ON st.transcript = tr.id
                    WHERE tr.company = @company AND tr.quarter = @quarter
                    ORDER BY st.number
                    """,
                    new { company = company.Value, quarter },
                    cancellationToken: cancellationToken
                )
            )
        ).ToList();
        return rows is [var first, ..]
            ? new Transcript(
                company.Value,
                quarter,
                new Uri(first.Location),
                [.. rows.Select(row => new Statement(company.Value, quarter, row.Number, row.Speaker, row.Role, row.Words))]
            )
            : null;
    }

    internal static async Task KeepAsync(ActionScope scope, string company, KeepTranscriptInput input, CancellationToken cancellationToken)
    {
        var transcript = await scope.Connection.ExecuteScalarAsync<long?>(
            scope.Command(
                """
                INSERT INTO transcripts (company, quarter, url, kept_at) VALUES (@company, @quarter, @url, @now)
                ON CONFLICT DO NOTHING
                RETURNING id
                """,
                new
                {
                    company,
                    quarter = input.Quarter,
                    url = input.Url.AbsoluteUri,
                    now = scope.Now,
                },
                cancellationToken
            )
        );
        if (transcript is not { } id)
        {
            return;
        }
        var number = 0;
        foreach (var statement in input.Statements)
        {
            number++;
            await scope.Connection.ExecuteAsync(
                scope.Command(
                    """
                    INSERT INTO transcript_statements (transcript, number, speaker, role, words)
                    VALUES (@id, @number, @speaker, @role, @words)
                    """,
                    new
                    {
                        id,
                        number,
                        speaker = statement.Speaker.Trim(),
                        role = statement.Role.Trim(),
                        words = statement.Words.Trim(),
                    },
                    cancellationToken
                )
            );
        }
    }

    internal static async Task<CitedStatement?> StatementOfAsync(ActionScope scope, Uri url, CancellationToken cancellationToken)
    {
        if (Statement.NumberIn(url) is not { } number)
        {
            return null;
        }
        var transcript = url.GetLeftPart(UriPartial.Query);
        return await scope.Connection.QuerySingleOrDefaultAsync<CitedStatement>(
            scope.Command(
                """
                SELECT st.id, st.words FROM transcripts tr JOIN transcript_statements st ON st.transcript = tr.id
                WHERE tr.url = @transcript AND st.number = @number
                """,
                new { transcript, number },
                cancellationToken
            )
        );
    }
}
