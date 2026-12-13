using Microsoft.Extensions.Options;
using Suwstocks.Server.Replay;

namespace Suwstocks.Server.Api;

internal static class DebugEndpoints
{
    public const string Route = "/api/debug";

    public static void MapDebug(this IEndpointRouteBuilder routes) =>
        routes.MapGet("/debug", (IOptions<DebugOptions> debug, IOptions<ReplayOptions> replay) =>
            new DebugMode(debug.Value.Enabled, debug.Value.Enabled && replay.Value.Enabled)
        );
}
