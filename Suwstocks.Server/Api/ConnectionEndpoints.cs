using Microsoft.Extensions.Options;
using Suwstocks.Server.Mcp;

namespace Suwstocks.Server.Api;

internal static class ConnectionEndpoints
{
    public static readonly IReadOnlyList<ReadTool> Reads =
    [
        new(
            "connection",
            "/api/connection",
            "Reads the address of this app's MCP door and whether the app is self-hosted on the owner's machine or deployed, which decides how Claude Desktop connects to it: self-hosted through an entry in its configuration file, deployed as a custom connector added by URL.",
            Read
        ),
    ];

    public static void MapConnection(this IEndpointRouteBuilder routes) => routes.MapGet("/connection", Read);

    private static Connection Read(IHttpContextAccessor http, IOptions<ConnectionOptions> options) =>
        Connection.At(options.Value.PublicAddress ?? OriginOf(http.HttpContext?.Request));

    private static Uri OriginOf(HttpRequest? request) =>
        request is null
            ? throw new InvalidOperationException("The connection is read only during a request, which gives the address it came to.")
        : request.Host.HasValue && Uri.TryCreate($"{request.Scheme}://{request.Host}", UriKind.Absolute, out var origin) ? origin
        : throw new BadHttpRequestException("The request has no usable Host header, so the address of the app is unknown.");
}
