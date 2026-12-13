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

    public async Task<CompanyBudget?> BudgetAsync(Ticker ticker, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var row = await connection.QuerySingleOrDefaultAsync<CompanyBudgetRow>(
            new CommandDefinition(
                "SELECT research_budget AS ResearchBudget, daily_budget AS DailyBudget FROM companies WHERE ticker = @ticker",
                new { ticker = ticker.Value },
                cancellationToken: cancellationToken
            )
        );
        return row?.ToBudget();
    }

    internal static Task<Company?> FindForChangeAsync(ActionScope scope, Ticker ticker, CancellationToken cancellationToken) =>
        scope.Connection.QuerySingleOrDefaultAsync<Company>(
            scope.Command($"{Select} WHERE ticker = @ticker FOR UPDATE", new { ticker = ticker.Value }, cancellationToken)
        );

    internal static Task AddAsync(ActionScope scope, Company company, CancellationToken cancellationToken) =>
        scope.Connection.ExecuteAsync(
            scope.Command(
                "INSERT INTO companies (ticker, name, followed) VALUES (@ticker, @name, @followed)",
                new
                {
                    ticker = company.Ticker,
                    name = company.Name,
                    followed = company.Followed,
                },
                cancellationToken
            )
        );

    internal static Task SetResearchBudgetAsync(
        ActionScope scope,
        Ticker ticker,
        BudgetProfile research,
        CancellationToken cancellationToken
    ) =>
        scope.Connection.ExecuteAsync(
            scope.Command(
                "UPDATE companies SET research_budget = @research WHERE ticker = @ticker",
                new { ticker = ticker.Value, research = KebabCase.Of(research) },
                cancellationToken
            )
        );

    internal static Task SetDailyBudgetAsync(ActionScope scope, Ticker ticker, BudgetProfile daily, CancellationToken cancellationToken) =>
        scope.Connection.ExecuteAsync(
            scope.Command(
                "UPDATE companies SET daily_budget = @daily WHERE ticker = @ticker",
                new { ticker = ticker.Value, daily = KebabCase.Of(daily) },
                cancellationToken
            )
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
