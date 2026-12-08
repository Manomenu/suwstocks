using Suwstocks.Server.Mcp;
using Suwstocks.Server.WorkLog;

namespace Suwstocks.Server.Api;

internal static class WorkLogEndpoints
{
    public static readonly IReadOnlyList<ReadTool> Reads =
    [
        new(
            "read-work-log",
            "/api/work-log/{day}",
            "Reads the work log of one UTC day (yyyy-MM-dd), oldest first: a line for every tool Claude called at this door and for every step of the product's researcher (a model call with its cost in dollars and its web searches, a tool call, the end of a run with its steps, total cost and failure). Use it to find clumsy or costly work; a change of data names its journal entry.",
            DayAsync
        ),
    ];

    public static void MapWorkLog(this IEndpointRouteBuilder routes) => routes.MapGet("/work-log/{day}", DayAsync);

    private static Task<IReadOnlyList<WorkLine>> DayAsync(DateOnly day, WorkLogFiles log, CancellationToken cancellationToken) =>
        log.DayAsync(day, cancellationToken);
}
