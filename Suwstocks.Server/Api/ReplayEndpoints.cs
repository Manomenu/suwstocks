using System.Text.Json;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Protocol;
using Suwbackkit.Server;
using Suwstocks.Ontology.Actions;
using Suwstocks.Server.Mcp;
using Suwstocks.Server.Research;

namespace Suwstocks.Server.Api;

internal static class ReplayEndpoints
{
    public static readonly IReadOnlyList<CommandTool> Tools =
    [
        new(
            "replay-day",
            "Shows the day the history replay of this app is on (empty before it starts) and the last day it can reach, today. The app runs on that day: every research and every source answers as of it.",
            (ReplaySteps steps) => steps.State
        ),
        new(
            "start-replay",
            "Starts the history replay on a past day, given as YYYY-MM-DD: the app lives on that day from now on. Start it before adding a company; then add the company, read its first research and settle its thesis with the owner as usual.",
            (ReplaySteps steps, IOptions<JsonOptions> json, DateOnly day, CancellationToken cancellationToken) =>
                Answer(steps.StartAsync(day, cancellationToken), json.Value.SerializerOptions)
        ),
        new(
            "next-day",
            "Moves the history replay one day on and runs what the app does on a new morning, such as researching every followed company. Refused while a research is still running and once the replay reached today.",
            (ReplaySteps steps, IOptions<JsonOptions> json, CancellationToken cancellationToken) =>
                Answer(steps.NextDayAsync(cancellationToken), json.Value.SerializerOptions)
        ),
        new(
            "go-to-day",
            "Moves the history replay on to a later day, given as YYYY-MM-DD, up to today, and runs that day's morning. The days skipped are like days the owner did not open the app: the morning research reads what happened since the company was last checked, as it does after an absence.",
            (ReplaySteps steps, IOptions<JsonOptions> json, DateOnly day, CancellationToken cancellationToken) =>
                Answer(steps.GoToAsync(day, cancellationToken), json.Value.SerializerOptions)
        ),
    ];

    public static void MapReplay(this IEndpointRouteBuilder routes)
    {
        var replay = routes.MapGroup("/replay");
        replay.MapGet("/", (ReplaySteps steps) => steps.State);
        replay
            .MapPost(
                "/start",
                async Task<Results<Ok<ReplayState>, ProblemHttpResult>> (
                    StartReplay input,
                    ReplaySteps steps,
                    CancellationToken cancellationToken
                ) => Http(await steps.StartAsync(input.Day, cancellationToken))
            )
            .ProducesRefusal<ReplayRefusal>(StatusCodes.Status409Conflict);
        replay
            .MapPost(
                "/next-day",
                async Task<Results<Ok<ReplayState>, ProblemHttpResult>> (ReplaySteps steps, CancellationToken cancellationToken) =>
                    Http(await steps.NextDayAsync(cancellationToken))
            )
            .ProducesRefusal<ReplayRefusal>(StatusCodes.Status409Conflict);
        replay
            .MapPost(
                "/go-to",
                async Task<Results<Ok<ReplayState>, ProblemHttpResult>> (
                    GoToDay input,
                    ReplaySteps steps,
                    CancellationToken cancellationToken
                ) => Http(await steps.GoToAsync(input.Day, cancellationToken))
            )
            .ProducesRefusal<ReplayRefusal>(StatusCodes.Status409Conflict);
    }

    private static Results<Ok<ReplayState>, ProblemHttpResult> Http(ServiceReply<ReplayState, ReplayRefusal> reply) =>
        reply.Match<Results<Ok<ReplayState>, ProblemHttpResult>>(
            state => TypedResults.Ok(state),
            refusal => Refusals.Refuse(StatusCodes.Status409Conflict, "The replay refused", refusal, ReplaySteps.Explained(refusal))
        );

    private static async Task<CallToolResult> Answer(Task<ServiceReply<ReplayState, ReplayRefusal>> asked, JsonSerializerOptions json) =>
        (await asked).Match(
            state => new CallToolResult { Content = [new TextContentBlock { Text = JsonSerializer.Serialize(state, json) }] },
            refusal => new CallToolResult
            {
                IsError = true,
                Content =
                [
                    new TextContentBlock { Text = $"Refused ({KebabCase.Of(refusal)}), nothing changed: {ReplaySteps.Explained(refusal)}" },
                ],
            }
        );
}
