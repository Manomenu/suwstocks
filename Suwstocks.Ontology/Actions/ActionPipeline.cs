using System.Globalization;
using Dapper;
using Npgsql;

namespace Suwstocks.Ontology.Actions;

public sealed class ActionPipeline(NpgsqlDataSource dataSource)
{
    private const string WriteEntry = $"""
        INSERT INTO journal (actor, action, company, subject_kind, subject_id, reason)
        VALUES (@actor, @action, @company, @subjectKind, @subjectId, @reason)
        RETURNING {JournalRow.Columns}
        """;

    public event EventHandler<ActionRanEventArgs>? Ran;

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
                            subjectKind = effect.Subject is { } subject ? KebabCase.Of(subject.Kind) : null,
                            subjectId = effect.Subject?.Id.ToString(CultureInfo.InvariantCulture),
                            reason = input.Reason,
                        },
                        cancellationToken
                    )
                );
                await transaction.CommitAsync(cancellationToken);
                var entry = row.ToEntry();
                Ran?.Invoke(this, new ActionRanEventArgs(entry));
                return ActionOutcome<JournalEntry>.Of(entry);
            },
            reason => Task.FromResult(ActionOutcome<JournalEntry>.Of(reason))
        );
    }
}
