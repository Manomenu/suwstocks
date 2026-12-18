using System.Text.Json;
using Dapper;
using Npgsql;
using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Companies;

namespace Suwstocks.Ontology.Knowledge;

public sealed class ConsensusStore(NpgsqlDataSource dataSource)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<Consensus?> ConsensusAsync(Ticker company, DateOnly readOn, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var row = await connection.QuerySingleOrDefaultAsync<ConsensusRow>(
            new CommandDefinition(
                "SELECT id, company, read_on AS ReadOn, url AS Location, periods::text AS Periods FROM consensus_copies WHERE company = @company AND read_on = @readOn",
                new { company = company.Value, readOn },
                cancellationToken: cancellationToken
            )
        );
        return row?.ToConsensus();
    }

    internal static Task KeepAsync(ActionScope scope, string company, KeepConsensusInput input, CancellationToken cancellationToken) =>
        scope.Connection.ExecuteAsync(
            scope.Command(
                """
                INSERT INTO consensus_copies (company, read_on, url, periods, kept_at)
                VALUES (@company, @readOn, @url, CAST(@periods AS jsonb), @now)
                ON CONFLICT DO NOTHING
                """,
                new
                {
                    company,
                    readOn = input.ReadOn,
                    url = input.Url.AbsoluteUri,
                    periods = JsonSerializer.Serialize(input.Periods, Json),
                    now = scope.Now,
                },
                cancellationToken
            )
        );

    internal static async Task<(long Id, Consensus Copy)?> CopyOfAsync(ActionScope scope, Uri url, CancellationToken cancellationToken)
    {
        var row = await scope.Connection.QuerySingleOrDefaultAsync<ConsensusRow>(
            scope.Command(
                "SELECT id, company, read_on AS ReadOn, url AS Location, periods::text AS Periods FROM consensus_copies WHERE url = @url",
                new { url = url.AbsoluteUri },
                cancellationToken
            )
        );
        return row is null ? null : (row.Id, row.ToConsensus());
    }
}
