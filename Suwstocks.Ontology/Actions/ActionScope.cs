using Dapper;
using Npgsql;

namespace Suwstocks.Ontology.Actions;

internal sealed class ActionScope(
    NpgsqlConnection connection,
    NpgsqlTransaction transaction,
    Actor actor,
    DateTimeOffset now,
    List<RanAlong> along
)
{
    public ActionScope(NpgsqlConnection connection, NpgsqlTransaction transaction, Actor actor, DateTimeOffset now)
        : this(connection, transaction, actor, now, []) { }

    public NpgsqlConnection Connection => connection;

    public Actor Actor => actor;

    public DateTimeOffset Now => now;

    public IReadOnlyList<RanAlong> Along => along;

    public CommandDefinition Command(string sql, object parameters, CancellationToken cancellationToken) =>
        new(sql, parameters, transaction, cancellationToken: cancellationToken);

    public Task<ActionOutcome<ActionEffect>> RunAlongAsync<TInput>(
        ActionDefinition<TInput> action,
        TInput input,
        CancellationToken cancellationToken
    )
        where TInput : IActionInput => RunAlongAsync(action, input, AlongActor(action.Actors), cancellationToken);

    public async Task<ActionOutcome<ActionEffect>> RunAlongAsync<TInput>(
        ActionDefinition<TInput> action,
        TInput input,
        Actor by,
        CancellationToken cancellationToken
    )
        where TInput : IActionInput
    {
        if (!action.Actors.Contains(by))
        {
            return ActionOutcome<ActionEffect>.Of(ActionRefusal.ActorNotAllowed);
        }
        var outcome = await action.RunAsync(input, new ActionScope(connection, transaction, by, now, along), cancellationToken);
        if (!outcome.IsRefused(out var effect, out _))
        {
            along.Add(new RanAlong(by, action.Name, effect, input.Reason));
        }
        return outcome;
    }

    private Actor AlongActor(IReadOnlySet<Actor> allowed) =>
        !allowed.Contains(actor) && AllowedActors.Owner.Contains(actor) ? Actor.OwnerViaAgent : actor;
}
