using Dapper;
using Npgsql;
using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Companies;

public sealed class CompanyStore(NpgsqlDataSource dataSource)
{
    private const string Select = "SELECT ticker, name, followed FROM companies";

    public async Task<IReadOnlyList<Company>> ListAsync(CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var companies = await connection.QueryAsync<Company>(
            new CommandDefinition($"{Select} ORDER BY ticker", cancellationToken: cancellationToken)
        );
        return [.. companies];
    }

    public async Task<Company?> FindAsync(Ticker ticker, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<Company>(
            new CommandDefinition($"{Select} WHERE ticker = @ticker", new { ticker = ticker.Value }, cancellationToken: cancellationToken)
        );
    }

    internal static Task<Company?> FindForChangeAsync(ActionScope scope, Ticker ticker, CancellationToken cancellationToken) =>
        scope.Connection.QuerySingleOrDefaultAsync<Company>(
            scope.Command($"{Select} WHERE ticker = @ticker FOR UPDATE", new { ticker = ticker.Value }, cancellationToken)
        );

    internal static Task AddAsync(ActionScope scope, Company company, CancellationToken cancellationToken) =>
        scope.Connection.ExecuteAsync(
            scope.Command("INSERT INTO companies (ticker, name, followed) VALUES (@Ticker, @Name, @Followed)", company, cancellationToken)
        );

    internal static Task SetFollowedAsync(ActionScope scope, Ticker ticker, bool followed, CancellationToken cancellationToken) =>
        scope.Connection.ExecuteAsync(
            scope.Command(
                "UPDATE companies SET followed = @followed WHERE ticker = @ticker",
                new { ticker = ticker.Value, followed },
                cancellationToken
            )
        );
}
