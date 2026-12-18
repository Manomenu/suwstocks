using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Npgsql;
using NpgsqlTypes;
using Suwstocks.Ontology.Actions;

namespace Suwstocks.Server.WorkLog;

internal sealed partial class WorkLogStore(IConfiguration configuration, TimeProvider clock, ILogger<WorkLogStore> logger)
    : IHostedService,
        IDisposable
{
    public const int MaxRows = 1000;

    private const string Table = """
        create table if not exists work_log (
            id bigserial primary key,
            at timestamptz not null,
            actor text not null,
            step text not null,
            tool text,
            company text,
            run bigint,
            input jsonb,
            items integer,
            bytes integer,
            refusal text,
            journal bigint,
            cost_usd numeric,
            searches integer,
            failure text,
            ms bigint
        )
        """;

    private const string OverBudgetColumns = """
        alter table work_log add column if not exists over_budget_usd numeric, add column if not exists over_budget_percent numeric,
            add column if not exists warning text
        """;

    private const string ScriptColumn = "alter table work_log add column if not exists script text";

    private readonly SemaphoreSlim opening = new(1, 1);
    private Opened? opened;

    public DateTimeOffset Now => clock.GetUtcNow();

    public async Task WriteAsync(WorkLine line)
    {
        try
        {
            await InsertAsync(line);
        }
        catch (NpgsqlException error)
        {
            LogWriteFailed(error, KebabCase.Of(line.Step), line.Tool);
        }
    }

    private async Task InsertAsync(WorkLine line)
    {
        var log = await OpenAsync(CancellationToken.None);
        await using var connection = new NpgsqlConnection(log.Writer);
        await connection.OpenAsync();
        await using var insert = new NpgsqlCommand(
            """
            insert into work_log (at, actor, step, tool, company, run, input, items, bytes, refusal, journal, cost_usd, searches, failure, ms, over_budget_usd, over_budget_percent, warning, script)
            values ($1, $2, $3, $4, $5, $6, $7, $8, $9, $10, $11, $12, $13, $14, $15, $16, $17, $18, $19)
            """,
            connection
        );
        insert.Parameters.Add(new NpgsqlParameter { Value = line.At });
        insert.Parameters.Add(new NpgsqlParameter { Value = KebabCase.Of(line.Actor) });
        insert.Parameters.Add(new NpgsqlParameter { Value = KebabCase.Of(line.Step) });
        insert.Parameters.Add(Nullable(line.Tool));
        insert.Parameters.Add(Nullable(line.Company));
        insert.Parameters.Add(Nullable(line.Run));
        insert.Parameters.Add(
            new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Jsonb, Value = line.Input is { } input ? input.GetRawText() : DBNull.Value }
        );
        insert.Parameters.Add(Nullable(line.Items));
        insert.Parameters.Add(Nullable(line.Bytes));
        insert.Parameters.Add(Nullable(line.Refusal));
        insert.Parameters.Add(Nullable(line.Journal));
        insert.Parameters.Add(Nullable(line.CostUsd));
        insert.Parameters.Add(Nullable(line.Searches));
        insert.Parameters.Add(Nullable(line.Failure is { } failure ? KebabCase.Of(failure) : null));
        insert.Parameters.Add(Nullable(line.Ms));
        insert.Parameters.Add(Nullable(line.OverBudgetUsd));
        insert.Parameters.Add(Nullable(line.OverBudgetPercent));
        insert.Parameters.Add(Nullable(line.Warning is { } warning ? KebabCase.Of(warning) : null));
        insert.Parameters.Add(Nullable(line.Script));
        await insert.ExecuteNonQueryAsync();
    }

    public async Task<JsonElement> QueryAsync(string sql, CancellationToken cancellationToken)
    {
        var log = await OpenAsync(cancellationToken);
        await using var connection = new NpgsqlConnection(log.Reader);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using var batch = new NpgsqlBatch(connection, transaction);
        batch.BatchCommands.Add(new NpgsqlBatchCommand("set transaction read only"));
        batch.BatchCommands.Add(new NpgsqlBatchCommand("set local statement_timeout = '10s'"));
        var asked = new NpgsqlBatchCommand(
            $"select coalesce(json_agg(r), '[]') from (select * from ({sql.Trim().TrimEnd(';')}\n) asked limit $1) r"
        );
        asked.Parameters.Add(new NpgsqlParameter { Value = MaxRows });
        batch.BatchCommands.Add(asked);
        var rows = (string?)await batch.ExecuteScalarAsync(cancellationToken) ?? "[]";
        return JsonSerializer.Deserialize<JsonElement>(rows);
    }

    public async Task StartAsync(CancellationToken cancellationToken) => await OpenAsync(cancellationToken);

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public void Dispose() => opening.Dispose();

    private static NpgsqlParameter Nullable(object? value) => new() { Value = value ?? DBNull.Value };

    private static string Quoted(string name) => $"\"{name.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";

    private async Task<Opened> OpenAsync(CancellationToken cancellationToken)
    {
        if (opened is { } open)
        {
            return open;
        }
        await opening.WaitAsync(cancellationToken);
        try
        {
            return opened ??= await CreateAsync(cancellationToken);
        }
        finally
        {
            opening.Release();
        }
    }

    private async Task<Opened> CreateAsync(CancellationToken cancellationToken)
    {
        var app = configuration.GetConnectionString("Default") ?? throw new InvalidOperationException("No ConnectionStrings:Default");
        var own = configuration.GetConnectionString("WorkLog");
        var writer = new NpgsqlConnectionStringBuilder(own ?? app);
        if (own is null)
        {
            writer.Database += "_log";
        }
        var database = writer.Database ?? throw new InvalidOperationException("No work log database");
        await EnsureDatabaseAsync(writer, database, cancellationToken);
        var reader = new NpgsqlConnectionStringBuilder(writer.ConnectionString)
        {
            Username = $"{database}_reader",
            Password = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes($"work-log-reader {database} {writer.Password}"))),
        };
        await using var connection = new NpgsqlConnection(writer.ConnectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using var schema = new NpgsqlBatch(connection, transaction);
        schema.BatchCommands.Add(new NpgsqlBatchCommand("select pg_advisory_xact_lock(hashtext('work_log'))"));
        schema.BatchCommands.Add(new NpgsqlBatchCommand(Table));
        schema.BatchCommands.Add(new NpgsqlBatchCommand(OverBudgetColumns));
        schema.BatchCommands.Add(new NpgsqlBatchCommand(ScriptColumn));
        schema.BatchCommands.Add(new NpgsqlBatchCommand("create index if not exists work_log_at on work_log (at)"));
        schema.BatchCommands.Add(
            new NpgsqlBatchCommand(
                $"do $$ begin create role {Quoted(reader.Username)} login; exception when duplicate_object then null; end $$"
            )
        );
        schema.BatchCommands.Add(new NpgsqlBatchCommand($"alter role {Quoted(reader.Username)} login password '{reader.Password}'"));
        schema.BatchCommands.Add(new NpgsqlBatchCommand($"grant connect on database {Quoted(database)} to {Quoted(reader.Username)}"));
        schema.BatchCommands.Add(new NpgsqlBatchCommand($"grant select on work_log to {Quoted(reader.Username)}"));
        await schema.ExecuteNonQueryAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new Opened(writer.ConnectionString, reader.ConnectionString);
    }

    private static async Task EnsureDatabaseAsync(
        NpgsqlConnectionStringBuilder writer,
        string database,
        CancellationToken cancellationToken
    )
    {
        var server = new NpgsqlConnectionStringBuilder(writer.ConnectionString) { Database = "postgres" };
        await using var connection = new NpgsqlConnection(server.ConnectionString);
        await connection.OpenAsync(cancellationToken);
        await using var exists = new NpgsqlCommand("select 1 from pg_database where datname = $1", connection);
        exists.Parameters.Add(new NpgsqlParameter { Value = database });
        if (await exists.ExecuteScalarAsync(cancellationToken) is not null)
        {
            return;
        }
        await using var create = new NpgsqlBatch(connection);
        create.BatchCommands.Add(new NpgsqlBatchCommand($"create database {Quoted(database)}"));
        try
        {
            await create.ExecuteNonQueryAsync(cancellationToken);
        }
        catch (PostgresException error) when (error.SqlState == PostgresErrorCodes.DuplicateDatabase) { }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "The work log did not take the line of {Step} {Tool}")]
    private partial void LogWriteFailed(Exception error, string step, string? tool);

    private sealed record Opened(string Writer, string Reader);
}
