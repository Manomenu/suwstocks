namespace Suwstocks.Server.Api;

internal static class ClockEndpoints
{
    public const string Route = "/api/clock";

    public static void MapClock(this IEndpointRouteBuilder routes) => routes.MapGet("/clock", Read);

    private static ServerTime Read(TimeProvider clock) => new(clock.GetUtcNow());
}
