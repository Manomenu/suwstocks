namespace Suwstocks.Twins.Logos;

internal static class LogoEndpoints
{
    public static void MapLogos(this IEndpointRouteBuilder routes) => routes.MapGet("/ticker/{ticker}.png", Serve);

    private static IResult Serve(string ticker) =>
        typeof(LogoEndpoints).Assembly.GetManifestResourceStream($"logos/{ticker.ToUpperInvariant()}.png") is { } sample
            ? Results.Stream(sample, "image/png")
            : Results.Text("not found", "text/plain", statusCode: StatusCodes.Status404NotFound);
}
