using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Suwbackkit.Server;
using Suwstocks.Ontology.Actions;

namespace Suwstocks.Server.Api;

internal sealed class ActionEndpoints(IEndpointRouteBuilder actions) : ActionDoor<RouteHandlerBuilder>
{
    public const string ActorHeader = "Actor";

    public static void Map(IEndpointRouteBuilder routes)
    {
        var registry = routes.ServiceProvider.GetRequiredService<ActionRegistry>();
        var actions = routes.MapGroup("/actions");
        actions.MapGet("/", () => registry.Actions.Select(action => new ActionListing(action.Name, [.. action.Actors.Order()])).ToList());
        var door = new ActionEndpoints(actions);
        foreach (var action in registry.Actions)
        {
            action.OpenAt(door);
        }
    }

    public override RouteHandlerBuilder Open<TInput>(ActionDefinition<TInput> action) =>
        actions
            .MapPost(
                $"/{KebabCase.Of(action.Name)}",
                async Task<Results<Ok<JournalEntry>, ProblemHttpResult>> (
                    TInput input,
                    [FromHeader(Name = ActorHeader)] string? actor,
                    ActionPipeline pipeline,
                    IOptions<DebugOptions> debug,
                    CancellationToken cancellationToken
                ) =>
                {
                    if (ActorOf(actor, debug.Value.Enabled) is not { } acting)
                    {
                        return TypedResults.Problem(
                            statusCode: StatusCodes.Status400BadRequest,
                            title: "Unknown actor",
                            detail: $"Leave out the {ActorHeader} header to act as the owner, or send {ActorHeader}: {KebabCase.Of(Actor.Agent)} to act as an agent; {ActorHeader}: {KebabCase.Of(Actor.OwnerInDebug)} is taken only while the debug mode is on."
                        );
                    }
                    var outcome = await pipeline.RunAsync(action, acting, input, cancellationToken);
                    return outcome.Match<Results<Ok<JournalEntry>, ProblemHttpResult>>(
                        entry => TypedResults.Ok(entry),
                        reason =>
                            Refusals.Refuse(
                                StatusCodes.Status422UnprocessableEntity,
                                "The action was refused",
                                reason,
                                RefusalDetail.Of(reason)
                            )
                    );
                }
            )
            .ProducesRefusal<ActionRefusal>(StatusCodes.Status422UnprocessableEntity);

    private static Actor? ActorOf(string? header, bool debug) =>
        header is null ? Actor.Owner
        : header == KebabCase.Of(Actor.Agent) ? Actor.Agent
        : debug && header == KebabCase.Of(Actor.OwnerInDebug) ? Actor.OwnerInDebug
        : null;
}
