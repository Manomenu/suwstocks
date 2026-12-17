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

    public ActionScope By(Actor by) => new(connection, transaction, by, now, along);

    public void Ran(RanAlong ran) => along.Add(ran);
}
