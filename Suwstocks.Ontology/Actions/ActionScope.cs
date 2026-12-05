using Dapper;
using Npgsql;

namespace Suwstocks.Ontology.Actions;

internal sealed class ActionScope(NpgsqlConnection connection, NpgsqlTransaction transaction, Actor actor)
{
    private readonly List<RanAlong> along = [];

    public NpgsqlConnection Connection => connection;

    public Actor Actor => actor;

    public IReadOnlyList<RanAlong> Along => along;

    public CommandDefinition Command(string sql, object parameters, CancellationToken cancellationToken) =>
        new(sql, parameters, transaction, cancellationToken: cancellationToken);

    public async Task<ActionOutcome<ActionEffect>> RunAlongAsync<TInput>(
        ActionDefinition<TInput> action,
        TInput input,
        CancellationToken cancellationToken
    )
        where TInput : IActionInput
    {
        var outcome = await action.RunAsync(input, this, cancellationToken);
        if (!outcome.IsRefused(out var effect, out _))
        {
            along.Add(new RanAlong(action.Name, effect, input.Reason));
        }
        return outcome;
    }
}
