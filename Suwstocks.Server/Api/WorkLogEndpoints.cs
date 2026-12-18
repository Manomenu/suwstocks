using System.Text.Json;
using Microsoft.AspNetCore.Http.HttpResults;
using ModelContextProtocol;
using Npgsql;
using Suwstocks.Server.Mcp;
using Suwstocks.Server.WorkLog;

namespace Suwstocks.Server.Api;

internal static class WorkLogEndpoints
{
    public const string Route = "/api/work-log";

    public static readonly IReadOnlyList<ReadTool> Reads =
    [
        new(
            "query-work-log",
            Route,
            "Runs one read-only PostgreSQL SELECT over the work log and returns its rows as JSON (at most "
                + $"{WorkLogStore.MaxRows}, 10 seconds). The log is kept forever in a database of its own and has one table, "
                + "work_log: id bigint, at timestamptz (UTC), actor text (claude, agent, owner), step text (tool-call, model-call, "
                + "run-end, script: code the researcher ran in its workspace), tool text, company text (ticker), run bigint (research run), input jsonb (the request; empty when a change names its journal entry), items integer "
                + "(rows a read returned), bytes integer (size of the result), refusal text (why a tool refused, as its reason names it), journal bigint (journal entry of a "
                + "change), cost_usd numeric (dollars from the model provider, or the price of a web search; null when the provider gave none), searches integer "
                + "(1 on the line of a web search), failure text (why a run ended early), ms bigint (duration), script text (id of the script a tool call came from, and of its script line). A line comes from "
                + "every tool Claude called at this door and every step of the product's researcher, and a run-end line closes each research run. Use it to find clumsy or "
                + "costly work.",
            QueryAsync
        ),
    ];

    public static void MapWorkLog(this IEndpointRouteBuilder routes) => routes.MapGet("/work-log", AnsweredAsync);

    private static async Task<JsonElement> QueryAsync(string sql, WorkLogStore log, CancellationToken cancellationToken)
    {
        try
        {
            return await log.QueryAsync(sql, cancellationToken);
        }
        catch (PostgresException error)
        {
            throw new McpException(error.MessageText, error);
        }
    }

    private static async Task<Results<Ok<JsonElement>, ProblemHttpResult>> AnsweredAsync(
        string sql,
        WorkLogStore log,
        CancellationToken cancellationToken
    )
    {
        try
        {
            return TypedResults.Ok(await log.QueryAsync(sql, cancellationToken));
        }
        catch (PostgresException error)
        {
            return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, detail: error.MessageText);
        }
    }
}
