using System.Globalization;
using Dapper;
using Npgsql;

namespace Suwstocks.Ontology.Actions;

public sealed class ActionPipeline(NpgsqlDataSource dataSource, TimeProvider clock)
{
    private const string WriteEntry = $"""
        INSERT INTO journal (at, actor, action, company, subject_kind, subject_id, reason)
        VALUES (@at, @actor, @action, @company, @subjectKind, @subjectId, @reason)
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
        var scope = new ActionScope(connection, transaction, actor, clock.GetUtcNow());
        var outcome = await action.RunAsync(input, scope, cancellationToken);
        if (outcome.IsRefused(out var effect, out var reason))
        {
            return ActionOutcome<JournalEntry>.Of(reason);
        }
        var along = new List<JournalEntry>();
        foreach (var ran in scope.Along)
        {
            along.Add(await WriteAsync(scope, ran.Actor, ran.Action, ran.Effect, ran.Reason, cancellationToken));
        }
        var entry = await WriteAsync(scope, actor, action.Name, effect, input.Reason, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        foreach (var written in along.Append(entry))
        {
            Ran?.Invoke(this, new ActionRanEventArgs(written));
        }
        return ActionOutcome<JournalEntry>.Of(entry);
    }

    private static async Task<JournalEntry> WriteAsync(
        ActionScope scope,
        Actor actor,
        ActionName action,
        ActionEffect effect,
        string? reason,
        CancellationToken cancellationToken
    )
    {
        var row = await scope.Connection.QuerySingleAsync<JournalRow>(
            scope.Command(
                WriteEntry,
                new
                {
                    at = scope.Now,
                    actor = KebabCase.Of(actor),
                    action = KebabCase.Of(action),
                    company = effect.Company,
                    subjectKind = effect.Subject is { } subject ? KebabCase.Of(subject.Kind) : null,
                    subjectId = effect.Subject?.Id.ToString(CultureInfo.InvariantCulture),
                    reason,
                },
                cancellationToken
            )
        );
        return row.ToEntry();
    }
}
