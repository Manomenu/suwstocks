using Dapper;
using Npgsql;

namespace Suwstocks.Ontology.Actions;

public sealed class Journal(NpgsqlDataSource dataSource)
{
    public async Task<IReadOnlyList<JournalEntry>> HistoryAsync(string company, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<JournalRow>(
            new CommandDefinition(
                $"SELECT {JournalRow.Columns} FROM journal WHERE company = @company ORDER BY id DESC",
                new { company },
                cancellationToken: cancellationToken
            )
        );
        return [.. rows.Select(row => row.ToEntry())];
    }
}
