using Microsoft.Extensions.Options;

namespace Suwstocks.Server.Api;

internal static class DebugEndpoints
{
    public const string Route = "/api/debug";

    public static void MapDebug(this IEndpointRouteBuilder routes) =>
        routes.MapGet("/debug", (IOptions<DebugOptions> options) => new DebugMode(options.Value.Enabled));
}
