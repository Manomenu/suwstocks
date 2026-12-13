using Microsoft.AspNetCore.Http.Json;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Server;
using Suwstocks.Ontology.Actions;

namespace Suwstocks.Server.Mcp;

internal static class McpDoor
{
    public const string Route = "/mcp";

    private const string Instructions =
        "These tools read and change the investment-thesis ontology of the owner's companies, the same ontology the open app shows. "
        + "Read before you propose a change, and change it only through these tools; run an owner-only action only when the owner "
        + "asked for it in so many words in this conversation. Never advise buying or selling.";

    public static IServiceCollection AddMcpDoor(
        this IServiceCollection services,
        IReadOnlyList<ReadTool> reads,
        IReadOnlyList<CommandTool> commands
    )
    {
        var names = reads.Select(read => read.Name).ToHashSet();
        services
            .AddMcpServer(options => options.ServerInstructions = Instructions)
            .WithHttpTransport(transport => transport.Stateless = true)
            .WithRequestFilters(filters => filters.AddCallToolFilter(next => McpWorkLog.Around(next, names)));
        services
            .AddOptions<McpServerOptions>()
            .Configure<IServiceProvider>(
                (options, provider) =>
                {
                    var json = provider.GetRequiredService<IOptions<JsonOptions>>().Value.SerializerOptions;
                    var door = new ActionTools(provider.GetRequiredService<ActionPipeline>(), json);
                    var tools = options.ToolCollection ??= [];
                    foreach (var action in provider.GetRequiredService<ActionRegistry>().Actions)
                    {
                        tools.Add(action.OpenAt(door));
                    }
                    foreach (var read in reads)
                    {
                        tools.Add(
                            McpServerTool.Create(
                                read.Query,
                                new McpServerToolCreateOptions
                                {
                                    Name = read.Name,
                                    Description = read.Description,
                                    ReadOnly = true,
                                    Services = provider,
                                    SerializerOptions = json,
                                }
                            )
                        );
                    }
                    foreach (var command in commands)
                    {
                        tools.Add(
                            McpServerTool.Create(
                                command.Command,
                                new McpServerToolCreateOptions
                                {
                                    Name = command.Name,
                                    Description = command.Description,
                                    Services = provider,
                                    SerializerOptions = json,
                                }
                            )
                        );
                    }
                }
            );
        return services;
    }

    public static void MapMcpDoor(this IEndpointRouteBuilder routes) => routes.MapMcp(Route).ExcludeFromDescription();
}
