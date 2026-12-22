using Suwstocks.Server.Mcp;

namespace Suwstocks.Server.Api;

internal sealed record Connection(Uri McpAddress, Installation Installation)
{
    public static Connection At(Uri origin) =>
        new(new Uri(origin, McpDoor.Route), origin.IsLoopback ? Installation.SelfHosted : Installation.Deployed);
}
