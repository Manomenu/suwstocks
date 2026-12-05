using System.ComponentModel;
using System.Text.Json;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Suwstocks.Ontology.Actions;

namespace Suwstocks.Server.Mcp;

internal sealed class ActionTools(ActionPipeline pipeline, JsonSerializerOptions json) : ActionDoor<McpServerTool>
{
    public override McpServerTool Open<TInput>(ActionDefinition<TInput> action)
    {
        var options = new McpServerToolCreateOptions
        {
            Name = KebabCase.Of(action.Name),
            Description = action.Description,
            SerializerOptions = json,
        };
        return action.Actors.Contains(Actor.Claude)
            ? McpServerTool.Create(
                (TInput input, CancellationToken cancellationToken) => RunAsync(action, Actor.Claude, input, cancellationToken),
                options
            )
            : McpServerTool.Create(
                (
                    [Description(
                        "Only the owner may run this action. True only when the owner asked for exactly this in so many words "
                            + "in this conversation; the journal then records it as the owner's, through Claude. "
                            + "False runs it as Claude, which this action refuses."
                    )]
                        bool ownerAsked,
                    TInput input,
                    CancellationToken cancellationToken
                ) => RunAsync(action, ownerAsked ? Actor.OwnerViaClaude : Actor.Claude, input, cancellationToken),
                options
            );
    }

    private async Task<CallToolResult> RunAsync<TInput>(
        ActionDefinition<TInput> action,
        Actor actor,
        TInput input,
        CancellationToken cancellationToken
    )
        where TInput : IActionInput
    {
        var outcome = await pipeline.RunAsync(action, actor, input, cancellationToken);
        return outcome.Match(
            entry => new CallToolResult { Content = [new TextContentBlock { Text = JsonSerializer.Serialize(entry, json) }] },
            reason => new CallToolResult
            {
                IsError = true,
                Content =
                [
                    new TextContentBlock { Text = $"Refused ({KebabCase.Of(reason)}), nothing changed: {RefusalDetail.Of(reason)}" },
                ],
            }
        );
    }
}
