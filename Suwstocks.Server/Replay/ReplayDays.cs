using Npgsql;

namespace Suwstocks.Server.Replay;

internal sealed class ReplayDays(NpgsqlDataSource dataSource) : IDisposable
{
    private readonly SemaphoreSlim moving = new(1, 1);
    private ReplayDay? current;

    public ReplayDay? Current => Volatile.Read(ref current);

    public async Task<T> OneAtATimeAsync<T>(Func<Task<T>> move, CancellationToken cancellationToken)
    {
        await moving.WaitAsync(cancellationToken);
        try
        {
            return await move();
        }
        finally
        {
            moving.Release();
        }
    }

    public async Task LoadAsync(CancellationToken cancellationToken)
    {
        await using var command = dataSource.CreateCommand("SELECT day, morning, entered_at FROM replay_days ORDER BY day DESC LIMIT 1");
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        Volatile.Write(
            ref current,
            await reader.ReadAsync(cancellationToken)
                ? new ReplayDay(
                    await reader.GetFieldValueAsync<DateOnly>(0, cancellationToken),
                    await reader.GetFieldValueAsync<DateTimeOffset>(1, cancellationToken),
                    await reader.GetFieldValueAsync<DateTimeOffset>(2, cancellationToken)
                )
                : null
        );
    }

    public async Task<ReplayDay> EnterAsync(DateOnly day, DateTimeOffset morning, CancellationToken cancellationToken)
    {
        var entered = new ReplayDay(day, morning.ToUniversalTime(), TimeProvider.System.GetUtcNow());
        await using var command = dataSource.CreateCommand("INSERT INTO replay_days (day, morning, entered_at) VALUES ($1, $2, $3)");
        command.Parameters.Add(new NpgsqlParameter { Value = entered.Day });
        command.Parameters.Add(new NpgsqlParameter { Value = entered.Morning });
        command.Parameters.Add(new NpgsqlParameter { Value = entered.EnteredAt });
        await command.ExecuteNonQueryAsync(cancellationToken);
        Volatile.Write(ref current, entered);
        return entered;
    }

    public void Dispose() => moving.Dispose();
}
