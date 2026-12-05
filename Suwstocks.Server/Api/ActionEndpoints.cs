using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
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
                    CancellationToken cancellationToken
                ) =>
                {
                    var agent = KebabCase.Of(Actor.Agent);
                    if (actor is not null && actor != agent)
                    {
                        return TypedResults.Problem(
                            statusCode: StatusCodes.Status400BadRequest,
                            title: "Unknown actor",
                            detail: $"Leave out the {ActorHeader} header to act as the owner, or send {ActorHeader}: {agent} to act as an agent."
                        );
                    }
                    var outcome = await pipeline.RunAsync(action, actor is null ? Actor.Owner : Actor.Agent, input, cancellationToken);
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
}
