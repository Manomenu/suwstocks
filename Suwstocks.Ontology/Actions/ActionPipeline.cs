using Dapper;
using Npgsql;

namespace Suwstocks.Ontology.Actions;

public sealed class ActionPipeline(NpgsqlDataSource dataSource)
{
    private const string WriteEntry = $"""
        INSERT INTO journal (actor, action, company, change, reason)
        VALUES (@actor, @action, @company, @change, @reason)
        RETURNING {JournalRow.Columns}
        """;

    public async Task<ActionOutcome<JournalEntry>> RunAsync<TInput>(
        ActionDefinition<TInput> action,
        Actor actor,
        TInput input,
        CancellationToken cancellationToken
    )
        where TInput : IActionInput
    {
        ArgumentNullException.ThrowIfNull(action);
        if (!action.Actors.Contains(actor))
        {
            return ActionOutcome<JournalEntry>.Of(ActionRefusal.ActorNotAllowed);
        }
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        var scope = new ActionScope(connection, transaction);
        var outcome = await action.RunAsync(input, scope, cancellationToken);
        return await outcome.Match<Task<ActionOutcome<JournalEntry>>>(
            async effect =>
            {
                var row = await connection.QuerySingleAsync<JournalRow>(
                    scope.Command(
                        WriteEntry,
                        new
                        {
                            actor = KebabCase.Of(actor),
                            action = KebabCase.Of(action.Name),
                            company = effect.Company,
                            change = effect.Change,
                            reason = input.Reason,
                        },
                        cancellationToken
                    )
                );
                await transaction.CommitAsync(cancellationToken);
                return ActionOutcome<JournalEntry>.Of(row.ToEntry());
            },
            reason => Task.FromResult(ActionOutcome<JournalEntry>.Of(reason))
        );
    }
}
